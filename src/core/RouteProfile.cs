using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;

namespace VaumisDevLauncher
{
    internal sealed class RouteProfile
    {
        private readonly Uri proxy;
        private static readonly string[] Names = { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "WS_PROXY", "WSS_PROXY", "NO_PROXY" };
        internal RouteProfile(Uri proxy) { this.proxy = proxy; }
        internal string Description { get { return proxy == null ? "Direct / OS-managed route (not proof of VPN)" : "Explicit HTTP proxy"; } }
        internal static Uri ParseProxy(string raw)
        {
            Uri uri;
            if (String.IsNullOrWhiteSpace(raw) || !Uri.TryCreate(raw.Trim(), UriKind.Absolute, out uri) ||
                uri.Scheme != "http" || uri.Port <= 0 || !String.IsNullOrEmpty(uri.UserInfo) ||
                uri.AbsolutePath != "/" || !String.IsNullOrEmpty(uri.Query) || !String.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("Enter a configured HTTP proxy URI without credentials, path or query.");
            return uri;
        }
        internal static RouteProfile Select(string mode, string manual, Uri[] destinations)
        {
            if (mode == "Direct") return new RouteProfile(null);
            if (mode == "Manual") return new RouteProfile(ParseProxy(manual));
            if (mode != "System") throw new ArgumentException("Select a route.");
            IWebProxy system = WebRequest.GetSystemWebProxy();
            Uri selected = null;
            foreach (Uri destination in destinations)
            {
                if (system.IsBypassed(destination))
                    throw new InvalidOperationException("System proxy bypasses an endpoint. Select Direct explicitly if authorized.");
                Uri actual = ParseProxy(system.GetProxy(destination).AbsoluteUri);
                if (selected != null && !selected.Equals(actual))
                    throw new InvalidOperationException("Different system proxy routes cannot be represented by one CLI environment.");
                selected = actual;
            }
            if (selected == null) throw new InvalidOperationException("No configured system proxy found.");
            return new RouteProfile(selected);
        }
        internal string CurlRouteArguments
        {
            get
            {
                string p=proxy==null?"":proxy.AbsoluteUri;
                if(p.IndexOfAny(new[]{'"','\r','\n','\\'})>=0) throw new ArgumentException("Invalid proxy argument.");
                return "--proxy \""+p+"\" --noproxy \""+(proxy==null?"*":"")+"\"";
            }
        }
        internal bool SameRoute(RouteProfile other)
        {
            return other != null && (proxy == null ? other.proxy == null : proxy.Equals(other.proxy));
        }

        // Check only the explicitly selected local proxy, never scan ports or alternate routes.
        // TCP acceptance alone does not establish that the listener is an HTTP proxy.
        internal bool CheckLocalListener(int timeoutMs, CancellationToken token)
        {
            if (timeoutMs <= 0) throw new ArgumentOutOfRangeException("timeoutMs");
            token.ThrowIfCancellationRequested();
            if (proxy == null || !proxy.IsLoopback) return true;
            IPAddress address;
            var addresses = new List<IPAddress>();
            if (IPAddress.TryParse(proxy.DnsSafeHost, out address))
            {
                if (!IPAddress.IsLoopback(address)) return false;
                addresses.Add(address);
            }
            else if (String.Equals(proxy.DnsSafeHost, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                addresses.Add(IPAddress.Loopback);
                if (Socket.OSSupportsIPv6) addresses.Add(IPAddress.IPv6Loopback);
            }
            else return false;
            foreach (IPAddress candidate in addresses)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    using (var client = new TcpClient(candidate.AddressFamily))
                    {
                        IAsyncResult pending = client.BeginConnect(candidate, proxy.Port, null, null);
                        using (WaitHandle ready = pending.AsyncWaitHandle)
                        {
                            int result = WaitHandle.WaitAny(new[] { ready, token.WaitHandle }, timeoutMs);
                            token.ThrowIfCancellationRequested();
                            if (result != 0) continue;
                            client.EndConnect(pending);
                            return true;
                        }
                    }
                }
                catch (SocketException) { }
            }
            return false;
        }
        internal void Apply(ProcessStartInfo psi)
        {
            // Child only; leave parent, user and machine settings intact.
            foreach (string name in Names) psi.EnvironmentVariables.Remove(name);
            if (proxy != null)
            {
                psi.EnvironmentVariables["HTTP_PROXY"] = proxy.AbsoluteUri;
                psi.EnvironmentVariables["HTTPS_PROXY"] = proxy.AbsoluteUri;
                psi.EnvironmentVariables["WS_PROXY"] = proxy.AbsoluteUri;
                psi.EnvironmentVariables["WSS_PROXY"] = proxy.AbsoluteUri;
            }
            psi.EnvironmentVariables["NO_PROXY"] = "localhost,127.0.0.1,::1";
        }
        internal static bool IsReachableStatus(int code)
        {
            // Authentication is not verified by an unauthenticated HEAD response.
            return (code >= 200 && code < 400) || code == 401 || code == 404 || code == 405;
        }
        internal HttpsProbe Probe(Uri endpoint, CancellationToken token)
        {
            return WindowsCurlProbe.Run(endpoint, proxy, token);
        }
    }
}

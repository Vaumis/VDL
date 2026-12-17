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
        internal bool IsDirect {get{return proxy==null;}}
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
            return SelectSystem(WebRequest.GetSystemWebProxy(),destinations);
        }
        // System means the OS policy as configured, not "force a proxy".
        // A uniformly direct system policy is supported; mixed routes cannot be
        // accurately represented in a single child environment. Never probe an alternate.
        internal static RouteProfile SelectSystem(IWebProxy system,Uri[] destinations)
        {
            if(system==null||destinations==null||destinations.Length==0)
                throw new InvalidOperationException("System route could not be determined.");
            Uri selected=null;bool initialized=false;
            foreach(Uri destination in destinations)
            {
                if(destination==null||!destination.IsAbsoluteUri)
                    throw new ArgumentException("Invalid route destination.");
                Uri actual=null;
                // Resolve once: PAC/Windows policy can change between a bypass
                // query and a separate proxy query. A destination returned by
                // GetProxy is the resolver's documented direct decision.
                Uri resolved=system.GetProxy(destination);
                if(resolved==null)
                {
                    // Older or third-party implementations may return null for
                    // bypass. Require explicit confirmation rather than guessing.
                    if(!system.IsBypassed(destination))
                        throw new InvalidOperationException("System route could not be determined.");
                }
                else if(!resolved.IsAbsoluteUri)
                    throw new InvalidOperationException("System route could not be determined.");
                else if(!resolved.Equals(destination))
                {
                    try{actual=ParseProxy(resolved.AbsoluteUri);}
                    catch(ArgumentException)
                    {
                        // Do not leak PAC credentials, proxy addresses or URI
                        // fragments. Readiness callers treat this as unavailable,
                        // not as permission to use a direct connection.
                        throw new InvalidOperationException("Windows selected a proxy that this client cannot represent safely. Check the configured route.");
                    }
                }
                if(initialized&&(selected==null?actual!=null:!selected.Equals(actual)))
                    throw new InvalidOperationException("System uses different routes for the required endpoints. One CLI environment cannot preserve them.");
                selected=actual;initialized=true;
            }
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
        internal string WinGetProxyArguments
        {
            get
            {
                if(proxy==null)return "--no-proxy";
                string value=proxy.AbsoluteUri;
                if(value.IndexOfAny(new[]{'"','\r','\n','\\'})>=0)throw new ArgumentException("Invalid WinGet proxy argument.");
                return "--proxy \""+value+"\"";
            }
        }
        internal bool SameRoute(RouteProfile other)
        {
            return other != null && (proxy == null ? other.proxy == null : proxy.Equals(other.proxy));
        }

        // Only a new full readiness probe may follow a loopback proxy which
        // Windows already selected in System mode. This covers VPN proxy port
        // rotation without choosing a proxy, scanning ports or falling back to
        // direct when the configured proxy disappears.
        internal bool CanRevalidateResolvedRoute(string mode,RouteProfile resolved)
        {
            if(SameRoute(resolved))return true;
            return mode=="System"&&resolved!=null&&resolved.proxy!=null&&resolved.proxy.IsLoopback&&
                (proxy==null||proxy.IsLoopback);
        }

        internal const string InterruptedRouteNeedsConfirmation="Windows route changed. Check again to confirm the new route.";
        // If a first check was interrupted before a route was pinned, the
        // restarted UI operation has no authority to discover a different
        // remote proxy or turn a disappearing proxy into direct traffic.
        internal bool CanResumeInterruptedCheck(string mode)
        {
            if(mode=="System")return proxy!=null&&proxy.IsLoopback;
            if(mode=="Manual")return proxy!=null;
            return mode=="Direct"&&proxy==null;
        }

        // A non-exported fingerprint of explicit local Windows proxy settings.
        // Never resolve PAC, open a socket, or expose the configured proxy here.
        internal static string ProxySettingsStamp(object enabled,object server)
        {
            string value=server as string??"";
            if(value.Length>4096)return null;
            using(var sha=System.Security.Cryptography.SHA256.Create())
            {
                string material=(enabled is int?((int)enabled).ToString(System.Globalization.CultureInfo.InvariantCulture):"-")+"\n"+value;
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(material)));
            }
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

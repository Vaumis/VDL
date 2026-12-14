using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace VaumisDevLauncher
{
    internal sealed class Dashboard : Form
    {
        private readonly ComboBox tool = new WorkspaceCombo(), mode = new WorkspaceCombo(), theme = new WorkspaceCombo(), language = new WorkspaceCombo();
        private readonly TextBox proxy = new TextBox(), folder = new TextBox();
        private readonly RichTextBox log = new RichTextBox();
        private readonly Label status = new Label(), phase = new Label(), navTitle = new Label();
        private readonly WorkspaceProgress progress = new WorkspaceProgress();
        private readonly Button scan = new WorkspaceButton(), launch = new WorkspaceButton(), cancel = new WorkspaceButton(), browse = new WorkspaceButton(), desktop = new WorkspaceButton(), daily = new WorkspaceButton(), save = new WorkspaceButton(), forget = new WorkspaceButton();
        private readonly RouteSessionGuard guard = new RouteSessionGuard(120000);
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private CancellationTokenSource active, updateCheck;
        private RouteProfile verifiedRoute;
        private string verifiedExe, verifiedFolder, verifiedDesktopId, verifiedSearchPath;
        private volatile bool closing;
        private bool verifiedAuth, verifiedDoctor;
        private bool updating;
        private readonly PackageChannel packageChannel=PackageIdentity.Detect();
        private readonly Button updateButton = new WorkspaceButton(), readinessButton = new WorkspaceButton(), installPreview=new WorkspaceButton();
        private readonly UpdateStatus updates=new UpdateStatus();
        private readonly Button checkUpdate=new WorkspaceButton(), storeUpdate=new WorkspaceButton(), refreshClients=new WorkspaceButton(), advancedToggle=new WorkspaceButton();
        private readonly Label updateStatus=new Label(), codexCard=new Label(), claudeCard=new Label(), selectedClient=new Label(), routeSummary=new Label();
        private readonly Dictionary<string,Control> pages=new Dictionary<string,Control>();
        private readonly Dictionary<string,Button> navigation=new Dictionary<string,Button>();
        private readonly Panel pageHost=new Panel();
        private readonly Dictionary<string,Control[]> settingsSections=new Dictionary<string,Control[]>();
        private readonly Dictionary<string,Button> settingsTabs=new Dictionary<string,Button>();
        private string settingsSection="Appearance";
        private readonly Button updateAlert=new WorkspaceButton();
        private readonly Label updateCheckDetail=new Label();
        private string updateFailure="";
        private Control advancedPanel;
        private string currentPage="Home";
        private bool automaticChecked;
        private DateTime nextAutomaticCheck=DateTime.MaxValue;
        private int updateGeneration;
        private PreviewNotice previewNotice;
        private DateTime previewCheckedUtc;
        private string previewSummary="";
        private readonly Button previewDownload=new WorkspaceButton(), cancelUpdate=new WorkspaceButton();
        private readonly Label previewDetails=new Label();
        private string uiLanguage="en";
        private bool translating;
        private readonly Dictionary<Control,string> sourceText=new Dictionary<Control,string>();
        private readonly CheckBox autoUpdates=new CheckBox{Text="Automatic release checks",AutoSize=true,Checked=true};
        internal Dashboard() : this(false) { }
        private Dashboard(bool offline,Action<bool> scanOverride=null,Action launchOverride=null)
        {
            Text = "VAUMIS Dev Launcher | " + ReleaseUpdate.Current.ToString(3) + " Preview";
            // Load the actual approved mark directly from this assembly, not the shell icon cache.
            using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("VAUMIS.Launcher.ico"))
            {
                if(stream==null)throw new InvalidOperationException("Embedded VAUMIS icon missing.");
                using(var mark=new Icon(stream,48,48))Icon=(Icon)mark.Clone();
            }
            ShowIcon=true;ShowInTaskbar=true;
            Size = new Size(1100, 740); MinimumSize = new Size(820, 600);
            StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 10F);
            AutoScaleMode = AutoScaleMode.Dpi;
            var shell=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            Controls.Add(shell);
            var nav=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(14,20,12,12),Tag="sidebar"};
            var brand=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Size=new Size(40,40),Margin=new Padding(5,0,0,8)};
            nav.Controls.Add(brand);
            navTitle.Text="VAUMIS";navTitle.Font=new Font("Segoe UI Semibold",19F);navTitle.AutoSize=true;
            nav.Controls.Add(navTitle);
            nav.Controls.Add(new Label{Text="DEV LAUNCHER",AutoSize=true,Margin=new Padding(3,0,3,24),Tag="muted"});
            foreach(string name in new[]{"Home","Connection","Clients","Settings"})
            {
                string pageName=name;
                var b=new WorkspaceButton{Text=name,Size=new Size(148,40),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,0,0),Tag="nav",Margin=new Padding(2,2,2,2)};
                b.Click+=delegate{ShowPage(pageName);};
                navigation.Add(name,b);nav.Controls.Add(b);
            }
            updateAlert.Text="Update available";updateAlert.Size=new Size(148,42);updateAlert.Tag="primary";updateAlert.Visible=false;updateAlert.Enabled=false;
            updateAlert.Click+=delegate{ShowPage("Settings");ShowSettingsSection("Software updates");};nav.Controls.Add(updateAlert);
            nav.Controls.Add(new Label{Text=ReleaseUpdate.Current.ToString(3)+"  /  Preview",AutoSize=true,Tag="muted",Margin=new Padding(5,24,0,0)});
            shell.Controls.Add(nav,0,0);pageHost.Dock=DockStyle.Fill;shell.Controls.Add(pageHost,1,0);
            tool.DropDownStyle=mode.DropDownStyle=theme.DropDownStyle=ComboBoxStyle.DropDownList;
            tool.Items.AddRange(new object[]{"Codex CLI","Claude Code"});tool.SelectedIndex=0;
            mode.Items.AddRange(new object[]{"System","Manual","Direct"});mode.SelectedIndex=0;
            theme.Items.AddRange(new object[]{"Dark","Light"});theme.SelectedIndex=0;
            proxy.Enabled=false;proxy.AccessibleName="HTTP proxy URI";
            folder.Text=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            scan.Text="Check environment";daily.Text="Check & launch";launch.Text="Open selected client";
            desktop.Text="Open Codex Desktop";cancel.Text="Cancel";
            scan.Tag="secondary";launch.Tag="secondary";daily.Tag="primary";
            save.Text="Save preferences";forget.Text="Forget preferences";
            browse.Text="Browse";browse.AutoSize=true;
            var home=NewPage("Home","Your development workspace","Choose your client and check readiness before opening a session.");
            var select=Card();AddTitle(select,"Active client");AddRow(select,1,"Client",tool);
            ConfigureLabel(selectedClient,"Installation not checked.");AddWide(select,selectedClient);
            AddWide(home,select);
            var connection=Card();AddTitle(connection,"Connection");
            ConfigureLabel(routeSummary,"System route");AddWide(connection,routeSummary);
            ConfigureLabel(status,"Check the selected environment to begin.");AddWide(connection,status);
            phase.AutoSize=true;phase.Text="Ready to check";phase.Tag="muted";AddWide(connection,phase);
            progress.Minimum=0;progress.Maximum=6;progress.Value=0;progress.Height=8;progress.Dock=DockStyle.Fill;progress.AccessibleName="Connection check progress";AddWide(connection,progress);
            AddWide(home,connection);
            AddWide(home,Actions(daily,scan,launch,cancel));
            var connectionLink=new WorkspaceButton{Text="Connection"};connectionLink.Click+=delegate{ShowPage("Connection");};
            var toolsLink=new WorkspaceButton{Text="Clients"};toolsLink.Click+=delegate{ShowPage("Clients");};
            AddWide(home,Actions(connectionLink,toolsLink));
            var routes=NewPage("Connection","Connection","Review the selected route and development directory. Technical details are optional.");
            var routeCard=Card();AddTitle(routeCard,"Network route");AddRow(routeCard,1,"Route",mode);
            AddRow(routeCard,2,"HTTP proxy",proxy);
            var details=Card();AddTitle(details,"Diagnostic details");
            var project=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Dock=DockStyle.Fill};
            project.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));project.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folder.Dock=DockStyle.Fill;project.Controls.Add(folder,0,0);project.Controls.Add(browse,1,0);
            AddRow(routeCard,3,"Project",project);
            log.Multiline=true;log.ReadOnly=true;log.ScrollBars=RichTextBoxScrollBars.Vertical;log.Height=142;log.Dock=DockStyle.Top;log.Font=new Font("Consolas",10F);log.AccessibleName="Sanitized diagnostic activity";
            AddWide(details,log);advancedPanel=details;
            advancedToggle.Text="Show advanced settings";advancedToggle.Click+=delegate{advancedPanel.Visible=!advancedPanel.Visible;advancedToggle.Text=advancedPanel.Visible?"Hide advanced settings":"Show advanced settings";};
            AddWide(routeCard,Actions(advancedToggle));AddWide(routes,routeCard);AddWide(routes,details);details.Visible=false;

            var clients=NewPage("Clients","Development clients","Local installation is separate from sign-in and service access.");
            var codex=Card();AddTitle(codex,"Codex CLI");ConfigureLabel(codexCard,"Installation not checked.");AddWide(codex,codexCard);
            var useCodex=new WorkspaceButton{Text="Select Codex"};useCodex.Click+=delegate{tool.SelectedIndex=0;ShowPage("Home");};
            var codexGuide=new WorkspaceButton{Text="Official setup"};codexGuide.Click+=delegate{OpenSetup("codex");};AddWide(codex,Actions(useCodex,codexGuide,desktop));AddWide(clients,codex);
            var claude=Card();AddTitle(claude,"Claude Code");ConfigureLabel(claudeCard,"Installation not checked.");AddWide(claude,claudeCard);
            var useClaude=new WorkspaceButton{Text="Select Claude Code"};useClaude.Click+=delegate{tool.SelectedIndex=1;ShowPage("Home");};
            var claudeGuide=new WorkspaceButton{Text="Official setup"};claudeGuide.Click+=delegate{OpenSetup("claude");};AddWide(claude,Actions(useClaude,claudeGuide));AddWide(clients,claude);
            refreshClients.Text="Refresh local inventory";refreshClients.Click+=delegate{RefreshClients();};AddWide(clients,Actions(refreshClients));
            var settings=NewPage("Settings","Settings","Personalize the workspace. Preferences are saved only on request.");
            var tabs=Card();var tabButtons=new List<Button>();
            foreach(string key in new[]{"Appearance","Software updates","Privacy and diagnostics","Install preview"})
            {
                string section=key;
                var tab=new WorkspaceButton{Text=key,Tag="nav",TextAlign=ContentAlignment.MiddleCenter};
                tab.Click+=delegate{ShowSettingsSection(section);};settingsTabs.Add(section,tab);tabButtons.Add(tab);
            }
            AddWide(tabs,Actions(tabButtons.ToArray()));AddWide(settings,tabs);
            var appearance=Card();AddTitle(appearance,"Appearance");AddRow(appearance,1,"Theme",theme);
            language.DropDownStyle=ComboBoxStyle.DropDownList;language.Items.AddRange(UiLanguage.LanguageNames());language.SelectedIndex=0;
            AddRow(appearance,2,"Language",language);AddWide(settings,appearance);
            var releaseCard=Card();AddTitle(releaseCard,"Software updates");AddTitle(releaseCard,"Installed version "+ReleaseUpdate.Current.ToString(3));
            ConfigureLabel(updateStatus,"Update status not checked.");updateStatus.Font=new Font("Segoe UI Semibold",11F);AddWide(releaseCard,updateStatus);
            ConfigureLabel(updateCheckDetail,"");updateCheckDetail.Tag="muted";AddWide(releaseCard,updateCheckDetail);
            updateButton.Text="Update";updateButton.Tag="primary";updateButton.Click+=delegate{InstallAvailableUpdate();};
            checkUpdate.Text="Check now";checkUpdate.Click+=delegate{CheckUpdates();};
            storeUpdate.Text="Open Store updates";storeUpdate.Click+=delegate{OpenStoreUpdates();};
            var releasePage=new WorkspaceButton{Text="Release notes"};releasePage.Click+=delegate{OpenProjectPage();};
            var evidencePage=new WorkspaceButton{Text="Build verification"};evidencePage.Click+=delegate{OpenPreviewEvidence();};
            previewDownload.Text="Download preview";previewDownload.Click+=delegate{OpenPreviewDownload();};
            ConfigureLabel(previewDetails,"");
            cancelUpdate.Text="Cancel";cancelUpdate.Click+=delegate{var operation=updateCheck??(updating?active:null);if(operation!=null){operation.Cancel();cancelUpdate.Enabled=false;}};
            AddWide(releaseCard,Actions(checkUpdate,previewDownload,updateButton,cancelUpdate,storeUpdate));AddWide(releaseCard,previewDetails);AddWide(releaseCard,Actions(evidencePage,releasePage));AddWide(releaseCard,autoUpdates);
            var autoHint=new Label{Tag="muted"};ConfigureLabel(autoHint,"Checks release metadata only. No automatic installation.");AddWide(releaseCard,autoHint);
            AddWide(settings,releaseCard);
            var ready=Card();AddTitle(ready,"Privacy and diagnostics");
            var explanation=new Label{Tag="muted"};ConfigureLabel(explanation,"Inspect the device locally and copy a report without account information.");AddWide(ready,explanation);
            readinessButton.Text="Create local report";readinessButton.Click+=delegate{ShowDeviceReadiness();};AddWide(ready,Actions(readinessButton));AddWide(settings,ready);
            var install=Card();AddTitle(install,"Install preview");
            var installHint=new Label{Tag="muted"};ConfigureLabel(installHint,"Install the current unsigned preview for your Windows account. A matching checksum is not a publisher signature.");AddWide(install,installHint);
            installPreview.Text="Install preview";installPreview.Click+=delegate{InstallCurrentPreview();};AddWide(install,Actions(installPreview));AddWide(settings,install);
            var preferences=Card();AddTitle(preferences,"Local preferences");
            var saveAppearance=new WorkspaceButton{Text="Save appearance"};saveAppearance.Click+=delegate{try{SaveAppearance();MessageBox.Show(this,L("Preferences saved."),L("Settings"));}catch(Exception){MessageBox.Show(this,L("Could not save preferences."),L("Settings"));}};
            AddWide(preferences,Actions(saveAppearance,save,forget));AddWide(settings,preferences);
            settingsSections.Add("Appearance",new Control[]{appearance,preferences});settingsSections.Add("Software updates",new Control[]{releaseCard});settingsSections.Add("Privacy and diagnostics",new Control[]{ready});settingsSections.Add("Install preview",new Control[]{install});
            RegisterText(this);ShowSettingsSection("Appearance");
            language.SelectedIndexChanged+=delegate{SetLanguage(UiLanguage.CodeAt(language.SelectedIndex));};
            autoUpdates.CheckedChanged+=delegate{nextAutomaticCheck=autoUpdates.Checked?DateTime.UtcNow.AddSeconds(3):DateTime.MaxValue;};
            ShowPage("Home");RenderUpdate();
            tool.AccessibleName = "AI development client"; mode.AccessibleName = "Network route";
            folder.AccessibleName = "Project directory"; theme.AccessibleName = "Color theme";
            launch.Enabled = cancel.Enabled = false;desktop.Enabled=DesktopAvailable();
            scan.Click += delegate { if(scanOverride!=null)scanOverride(false);else BeginScan(false); }; daily.Click += delegate { if(scanOverride!=null)scanOverride(true);else BeginScan(true); };
            save.Click += delegate { SavePreferences(); }; forget.Click += delegate { ForgetPreferences(); }; cancel.Click += delegate { Invalidate("Cancelled."); };
            launch.Click += delegate { if(launchOverride!=null)launchOverride();else Launch(); };
            desktop.Click += delegate { OpenDesktop(); };
            browse.Click += delegate { using (var d = new FolderBrowserDialog()) { if (d.ShowDialog(this) == DialogResult.OK) folder.Text = d.SelectedPath; } };
            tool.SelectedIndexChanged += delegate { Invalidate("Tool changed.",!updating); };
            mode.SelectedIndexChanged += delegate { proxy.Enabled = mode.Text == "Manual"; Invalidate("Route changed."); ResetUpdate(); };
            proxy.TextChanged += delegate { Invalidate("Proxy changed."); ResetUpdate(); }; folder.TextChanged += delegate { Invalidate("Project changed.",!updating); };
            theme.SelectedIndexChanged += delegate { ApplyTheme(this, theme.Text == "Dark"); ApplyTitleBar(); };
            ApplyTheme(this, true);
            timer.Interval = 1000;
            timer.Tick += delegate
            {
                if(verifiedRoute!=null&&!guard.IsFresh())Invalidate("Check expired. Verify again.",false);
                if(updates.Expire())RenderUpdate();
                if(previewNotice!=null&&!PreviewFresh()){previewNotice=null;previewSummary="Update status not checked.";RenderUpdate();}
                if(autoUpdates.Checked&&!closing&&updateCheck==null&&!updating&&packageChannel==PackageChannel.Standalone&&DateTime.UtcNow>=nextAutomaticCheck)
                { nextAutomaticCheck=DateTime.MaxValue; CheckUpdates(); }
            };
            if (!offline)
            {
                RestorePreferences();
                RefreshClients();
                Shown+=delegate{if(!automaticChecked){automaticChecked=true;nextAutomaticCheck=DateTime.UtcNow.AddSeconds(3);}};
                timer.Start();
                NetworkChange.NetworkAddressChanged += NetworkChanged;
                SystemEvents.PowerModeChanged += PowerChanged;
            }
            FormClosing += delegate { closing = true; guard.Invalidate(); if (active != null) active.Cancel(); if(updateCheck!=null)updateCheck.Cancel(); timer.Stop(); };
            Disposed += delegate
            {
                if (!offline) { NetworkChange.NetworkAddressChanged -= NetworkChanged; SystemEvents.PowerModeChanged -= PowerChanged; }
                timer.Dispose();
            };
        }
        private string L(string value){return UiLanguage.Translate(uiLanguage,value);}
        private void RegisterText(Control control)
        {
            if(control is Label||control is Button||control is CheckBox)
            {
                sourceText[control]=control.Text;
                control.TextChanged+=delegate
                {
                    if(translating)return;
                    sourceText[control]=control.Text;
                    translating=true;
                    try{control.Text=L(control.Text);}finally{translating=false;}
                };
            }
            foreach(Control child in control.Controls)RegisterText(child);
        }
        private static void SuspendTree(Control root,List<Control> nodes)
        {
            root.SuspendLayout();nodes.Add(root);
            foreach(Control child in root.Controls)SuspendTree(child,nodes);
        }
        private void SetLanguage(string code)
        {
            if(!UiLanguage.Supported(code))return;
            uiLanguage=code;
            bool rtl=UiLanguage.IsRtl(code);
            var suspended=new List<Control>();
            SuspendTree(this,suspended);
            translating=true;
            try
            {
                foreach(var entry in sourceText)entry.Key.Text=L(entry.Value);
                // The fixed navigation rail remains on the left. Page content is RTL.
                pageHost.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;
                foreach(var page in pages.Values)page.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;
                foreach(var nav in navigation.Values){nav.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;nav.TextAlign=rtl?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft;}
                foreach(var control in new Control[]{folder,proxy,log,tool,mode,theme,language})control.RightToLeft=RightToLeft.No;
                tool.Invalidate();mode.Invalidate();theme.Invalidate();
            }
            finally
            {
                translating=false;
                for(int i=suspended.Count-1;i>=0;i--)suspended[i].ResumeLayout(false);
            }
            // Perform one layout pass rather than recomputing nested grids for each label.
            foreach(Control node in suspended)node.PerformLayout();
            RenderUpdate();
        }
        private static TableLayoutPanel Card()
        {
            var c=new TableLayoutPanel{ColumnCount=2,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,Padding=new Padding(12),Margin=new Padding(0,0,0,10),Tag="card"};
            c.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,122));c.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            return c;
        }
        private static void ConfigureLabel(Label label,string value)
        { label.Text=value;label.AutoSize=true;label.MaximumSize=new Size(490,0);label.Margin=new Padding(3,6,3,9); }
        private static void AddWide(TableLayoutPanel panel,Control control)
        { int row=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(control,0,row);panel.SetColumnSpan(control,2); }
        private static void AddTitle(TableLayoutPanel panel,string value)
        { AddWide(panel,new Label{Text=value,AutoSize=true,Font=new Font("Segoe UI Semibold",12F),Margin=new Padding(3,0,3,8)}); }
        private static FlowLayoutPanel Actions(params Button[] buttons)
        {
            var p=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,WrapContents=true,Margin=new Padding(0,6,0,4)};
            foreach(var b in buttons){b.AutoSize=true;b.Padding=new Padding(9,4,9,4);b.Margin=new Padding(3,3,7,3);p.Controls.Add(b);}
            return p;
        }
        private TableLayoutPanel NewPage(string name,string title,string description)
        {
            var panel=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(20,18,20,10)};
            var grid=new TableLayoutPanel{ColumnCount=2,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            var titleLabel=new Label{Text=title,AutoSize=true,Font=new Font("Segoe UI Semibold",21F),Margin=new Padding(0,0,0,6)};
            var sub=new Label{Tag="muted"};ConfigureLabel(sub,description);sub.Margin=new Padding(0,0,0,20);
            AddWide(grid,titleLabel);AddWide(grid,sub);panel.Controls.Add(grid);pageHost.Controls.Add(panel);panel.Visible=false;pages.Add(name,panel);return grid;
        }
        private void ShowSettingsSection(string section)
        {
            if(!settingsSections.ContainsKey(section))return;
            settingsSection=section;
            foreach(var group in settingsSections)foreach(Control card in group.Value)card.Visible=group.Key==settingsSection;
            foreach(var tab in settingsTabs){tab.Value.Tag=tab.Key==settingsSection?"nav-active":"nav";ApplyTheme(tab.Value,theme.Text!="Light");}
        }
        private void ShowPage(string name)
        {
            currentPage=name;
            foreach(var p in pages)p.Value.Visible=p.Key==name;
            pages[name].BringToFront();
            if(name=="Settings")ShowSettingsSection(settingsSection);
            foreach(var item in navigation)item.Value.Tag=item.Key==currentPage?"nav-active":"nav";
            ApplyTheme(this,theme.Text!="Light");
            if(advancedPanel!=null&&name=="Connection"&&mode.Text=="Manual"){advancedPanel.Visible=true;advancedToggle.Text="Hide advanced settings";}
            RenderUpdate();
        }
        private void RefreshClients()
        {
            try
            {
                string project=folder.Text,path=CliPathGuard.CurrentSearchPath(Environment.GetEnvironmentVariable("PATH"),project),home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                bool codex=CliPathGuard.ResolveInstalled("codex",project,path,home)!=null,claude=CliPathGuard.ResolveInstalled("claude",project,path,home)!=null;
                codexCard.Text=codex?"Installed • sign-in and service access not verified":"Not found • review official setup";
                claudeCard.Text=claude?"Installed • sign-in and service access not verified":"Not found • review official setup";
                if(verifiedRoute!=null&&guard.IsFresh())
                {
                    string auth=verifiedAuth?"Local sign-in configured":"Local sign-in not confirmed";
                    if(tool.Text=="Codex CLI")
                        codexCard.Text="Installed • "+auth+" • "+(verifiedDoctor?"Network checks passed":"Network readiness not confirmed")+" • "+(verifiedDesktopId!=null?"Desktop registration found":"Desktop registration not confirmed")+" • Model access not tested";
                    else
                        claudeCard.Text="Installed • "+auth+" • HTTPS checks passed • Model access not tested";
                }
                Control current=tool.Text=="Codex CLI"?codexCard:claudeCard;
                string canonical;
                selectedClient.Text=sourceText.TryGetValue(current,out canonical)?canonical:current.Text;
            }
            catch(Exception){codexCard.Text=claudeCard.Text=selectedClient.Text="Local inventory unavailable.";}
        }
        private void OpenSetup(string name)
        {
            string address=name=="claude"?"https://code.claude.com/docs/en/setup":"https://developers.openai.com/codex/cli/";
            try{Process.Start(new ProcessStartInfo(address){UseShellExecute=true});}
            catch(Exception){status.Text="Could not open official setup documentation.";}
        }
        private void OpenStoreUpdates()
        {
            if(packageChannel!=PackageChannel.Packaged)return;
            try{Process.Start(new ProcessStartInfo("ms-windows-store://downloadsandupdates"){UseShellExecute=true});}
            catch(Exception){updateStatus.Text="Open Microsoft Store Library to manage package updates.";}
        }
        private void RenderUpdate()
        {
            bool standalone=packageChannel==PackageChannel.Standalone;
            updateButton.Visible=standalone&&ReleaseUpdate.TrustConfigured;
            checkUpdate.Visible=standalone;
            previewDownload.Visible=standalone&&!ReleaseUpdate.TrustConfigured;
            storeUpdate.Visible=packageChannel==PackageChannel.Packaged;
            updateButton.Enabled=standalone&&updates.CanInstall(active!=null||updating||updateCheck!=null,ReleaseUpdate.TrustConfigured);
            checkUpdate.Enabled=standalone&&updateCheck==null&&!updating;
            launch.Enabled=active==null&&!updating&&verifiedRoute!=null&&verifiedExe!=null&&guard.IsFresh();
            storeUpdate.Enabled=active==null&&!updating;
            string summary=standalone?updates.Summary:packageChannel==PackageChannel.Packaged?"Updates are managed by Microsoft Store.":"Package identity unavailable; updates disabled.";
            if(standalone&&!ReleaseUpdate.TrustConfigured&&!String.IsNullOrEmpty(previewSummary))summary=previewSummary;
            updateStatus.Text=summary;
            previewDownload.Enabled=standalone&&!ReleaseUpdate.TrustConfigured&&PreviewFresh()&&updateCheck==null&&!updating;
            bool notice=standalone&&(ReleaseUpdate.TrustConfigured?updates.State==UpdateState.Available&&updates.Fresh:PreviewFresh());
            updateAlert.Enabled=notice;updateAlert.Visible=notice;
            updateCheckDetail.Text=String.IsNullOrEmpty(updateFailure)?(previewCheckedUtc==DateTime.MinValue?"":"Last check (UTC): "+previewCheckedUtc.ToString("yyyy-MM-dd HH:mm")):updateFailure;
            var updateOperation=updateCheck??(updating?active:null);
            cancelUpdate.Visible=standalone&&updateOperation!=null;
            cancelUpdate.Enabled=updateOperation!=null&&!updateOperation.IsCancellationRequested;
            previewDownload.Tag=previewDownload.Enabled?"primary":"secondary";
            updateButton.Tag=updateButton.Enabled?"primary":"secondary";
            ApplyTheme(previewDownload,theme.Text!="Light");ApplyTheme(updateButton,theme.Text!="Light");
            previewDetails.Visible=standalone&&!ReleaseUpdate.TrustConfigured;
            previewDetails.Text=previewNotice!=null&&PreviewFresh()?"SHA-256: "+previewNotice.Digest:"Unsigned preview: manual download only. Automatic installation is disabled.";
            desktop.Enabled=DesktopAvailable();
            autoUpdates.Enabled=standalone;
            installPreview.Enabled=standalone&&active==null&&!updating;
        }
        private void ResetUpdate()
        {
            updateGeneration++;if(updateCheck!=null)updateCheck.Cancel();updates.Reset();previewNotice=null;previewSummary="";updateFailure="";previewCheckedUtc=DateTime.MinValue;
            nextAutomaticCheck=autoUpdates.Checked&&automaticChecked?DateTime.UtcNow.AddMinutes(2):DateTime.MaxValue;RenderUpdate();
        }
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBar();
        }
        private void ApplyTitleBar()
        {
            if(!IsHandleCreated || SystemInformation.HighContrast) return;
            try
            {
                int dark=theme.Text=="Dark"?1:0;
                if(DwmSetWindowAttribute(Handle,20,ref dark,sizeof(int))!=0)
                    DwmSetWindowAttribute(Handle,19,ref dark,sizeof(int));
            }
            catch(DllNotFoundException) {}
            catch(EntryPointNotFoundException) {}
        }
        private void InstallCurrentPreview()
        {
            if(packageChannel!=PackageChannel.Standalone||active!=null||updating)return;
            using(var dialog=new Form())
            {
                dialog.Text=L("Install preview");dialog.StartPosition=FormStartPosition.CenterParent;
                dialog.Size=new Size(660,280);dialog.MinimumSize=new Size(540,260);
                dialog.Font=Font;dialog.Icon=Icon;
                var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,AutoScroll=true,Padding=new Padding(16)};
                var hint=new Label{AutoSize=true,MaximumSize=new Size(560,0),Text=L("Enter the expected SHA-256 from the verified build record. This unsigned preview has no verified publisher. No Windows security settings will be changed.")};
                var digest=new TextBox{MaxLength=64,Dock=DockStyle.Top,RightToLeft=RightToLeft.No};
                var ok=new WorkspaceButton{Text=L("Install preview"),DialogResult=DialogResult.OK,Enabled=false};
                var no=new WorkspaceButton{Text=L("Cancel"),DialogResult=DialogResult.Cancel};
                digest.TextChanged+=delegate{ok.Enabled=ReleaseUpdate.IsHex(digest.Text.Trim().ToLowerInvariant());};
                AddWide(panel,hint);AddWide(panel,digest);AddWide(panel,Actions(ok,no));
                dialog.Controls.Add(panel);dialog.AcceptButton=ok;dialog.CancelButton=no;
                if(UiLanguage.IsRtl(uiLanguage)){panel.RightToLeft=RightToLeft.Yes;digest.RightToLeft=RightToLeft.No;}
                ApplyTheme(dialog,theme.Text=="Dark");
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(active!=null||updating)return;
                try
                {
                    PreviewInstall.InstallCurrent(Application.ExecutablePath,digest.Text.Trim().ToLowerInvariant());
                    MessageBox.Show(this,L("Preview installed. Open VAUMIS Dev Launcher (Preview) from the Start menu."),L("Install preview"));
                }
                catch(Exception){MessageBox.Show(this,L("Installation refused or unavailable. Check the expected checksum and local permissions."),L("Install preview"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }
        }
        private async void ShowDeviceReadiness()
        {
            if(active!=null||updating)return;
            // Local inventory does not authorize launch or provider access.
            Invalidate("Inspecting local client installations...");
            var own=new CancellationTokenSource();
            active=own;
            scan.Enabled=daily.Enabled=readinessButton.Enabled=false;RenderUpdate();
            cancel.Enabled=true;
            string project=folder.Text, executable=Application.ExecutablePath;
            string path=Environment.GetEnvironmentVariable("PATH");
            string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            try
            {
                string report=await Task.Run(delegate { return DeviceReadiness.Inspect(executable,project,path,home,packageChannel,own.Token); },own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(closing)return;
                status.Text="Local inventory completed. No model requests or provider network checks.";
                using(var dialog=new Form())
                {
                    dialog.Text="VAUMIS | "+L("Device readiness");
                    dialog.StartPosition=FormStartPosition.CenterParent;
                    dialog.Size=new Size(760,520);
                    dialog.MinimumSize=new Size(540,360);
                    dialog.Font=Font; dialog.Icon=Icon;
                    var body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,Text=report,WordWrap=false};
                    var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(8)};
                    var copy=new WorkspaceButton{Text=L("Copy report"),AutoSize=true};
                    var done=new WorkspaceButton{Text=L("Close"),AutoSize=true,DialogResult=DialogResult.OK};
                    copy.Click+=delegate { try{Clipboard.SetText(report);copy.Text=L("Copied");}catch(ExternalException){copy.Text=L("Clipboard unavailable");} };
                    buttons.Controls.Add(copy);buttons.Controls.Add(done);
                    dialog.Controls.Add(body);dialog.Controls.Add(buttons);
                    dialog.AcceptButton=done;dialog.CancelButton=done;
                    ApplyTheme(dialog,theme.Text=="Dark");
                    dialog.ShowDialog(this);
                }
            }
            catch(OperationCanceledException){if(!closing)status.Text="Local inventory cancelled.";}
            catch(Exception ex){if(!closing){status.Text="Local inventory unavailable.";Write("Readiness error: "+ex.GetType().Name);}}
            finally
            {
                active=null;own.Dispose();
                if(!closing){scan.Enabled=daily.Enabled=readinessButton.Enabled=true;cancel.Enabled=false;RenderUpdate();}
            }
        }
        private bool PreviewFresh()
        {
            DateTime now=DateTime.UtcNow;
            return previewNotice!=null&&now>=previewCheckedUtc&&now-previewCheckedUtc<TimeSpan.FromMinutes(30)&&previewNotice.CanOpen(now,false);
        }
        private void OpenPreviewDownload()
        {
            if(packageChannel!=PackageChannel.Standalone||ReleaseUpdate.TrustConfigured||updateCheck!=null||updating||!PreviewFresh())return;
            PreviewNotice selected=previewNotice;
            if(MessageBox.Show(this,L("Open the official preview download page? This file is unsigned. Verify the build checksum independently before running it. No file will be installed automatically."),L("Download preview"),MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
            if(selected!=previewNotice||!PreviewFresh()||updateCheck!=null||updating)return;
            try{Process.Start(new ProcessStartInfo(selected.DownloadPage){UseShellExecute=true});}
            catch(Exception){previewSummary="Update check unavailable. Use Check now to try again.";previewNotice=null;RenderUpdate();}
        }
        private void OpenPreviewEvidence()
        {
            string url=PreviewFresh()?previewNotice.EvidencePage:"https://github.com/Vaumis/vaumis-dev-launcher/blob/develop/route-session-guard/docs/BUILD-EVIDENCE.md";
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception){updateFailure="Could not open official release page.";RenderUpdate();}
        }
        // Metadata checks only: keep availability fresh and retry transient failures at a bounded interval.
        private static DateTime NextUpdateCheck(DateTime now,bool enabled,bool available,bool failed)
        {
            if(!enabled)return DateTime.MaxValue;
            if(failed)return now.AddMinutes(15);
            return available?now.AddMinutes(25):now.AddHours(12);
        }
        private async void CheckUpdates()
        {
            if(closing||updateCheck!=null||updating||packageChannel!=PackageChannel.Standalone)return;
            updates.Checking();previewNotice=null;updateFailure="";previewSummary="Checking the official release channel...";nextAutomaticCheck=DateTime.MaxValue;
            int generation=++updateGeneration;
            var own=new CancellationTokenSource();updateCheck=own;RenderUpdate();
            string selectedMode=mode.Text,manual=proxy.Text;
            try
            {
                bool trusted=ReleaseUpdate.TrustConfigured;
                var endpoints=new[]{new Uri(trusted?ReleaseUpdate.Api:PreviewNotice.Endpoint)};
                RouteProfile route=await Task.Run(delegate{return RouteProfile.Select(selectedMode,manual,endpoints);},own.Token);
                if(!await Task.Run(delegate{return route.CheckLocalListener(1500,own.Token);},own.Token))throw new InvalidOperationException("Selected local proxy is unavailable.");
                if(trusted)
                {
                    ReleaseCandidate candidate=await Task.Run(delegate{return ReleaseUpdate.Check(route,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(generation!=updateGeneration)return;
                    updates.Result(candidate,true);
                }
                else
                {
                    PreviewNotice notice=await Task.Run(delegate{return ReleaseUpdate.CheckPreview(route,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(generation!=updateGeneration)return;
                    previewNotice=notice;previewCheckedUtc=DateTime.UtcNow;
                    previewSummary=notice==null?"No newer preview found.":"Unsigned preview available: "+notice.Version.ToString(3);
                    updates.Result(null,false);
                }
                previewCheckedUtc=DateTime.UtcNow;
                nextAutomaticCheck=NextUpdateCheck(DateTime.UtcNow,autoUpdates.Checked,previewNotice!=null||updates.State==UpdateState.Available,false);
            }
            catch(OperationCanceledException){if(generation==updateGeneration){updates.Reset();previewSummary="";updateFailure="Cancelled";}}
            catch(Exception ex){if(generation==updateGeneration){updates.Failure();previewNotice=null;previewCheckedUtc=DateTime.UtcNow;previewSummary="Update check unavailable. Use Check now to try again.";updateFailure=ex is InvalidOperationException||ex is ArgumentException||ex is FormatException?ex.Message:"Update diagnostic: "+ex.GetType().Name;nextAutomaticCheck=NextUpdateCheck(DateTime.UtcNow,autoUpdates.Checked,false,true);}}
            finally
            {
                updateCheck=null;own.Dispose();
                if(!closing)RenderUpdate();
            }
        }
        private async void InstallAvailableUpdate()
        {
            if(packageChannel!=PackageChannel.Standalone||!updates.CanInstall(active!=null||updating||updateCheck!=null,ReleaseUpdate.TrustConfigured))return;
            ReleaseCandidate candidate=updates.Candidate;
            int generation=updateGeneration;
            if(MessageBox.Show(this,UiLanguage.Format(uiLanguage,"Download and verify version {0}? The current version will be retained.",candidate.Version.ToString(3)),L("VAUMIS update"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            if(generation!=updateGeneration||!updates.CanInstall(active!=null||updating||updateCheck!=null,ReleaseUpdate.TrustConfigured)||updates.Candidate!=candidate)return;
            Invalidate("Preparing an explicitly approved software update...");
            updating=true;updates.Installing();var own=new CancellationTokenSource();active=own;
            scan.Enabled=daily.Enabled=readinessButton.Enabled=false;cancel.Enabled=true;RenderUpdate();
            string selectedMode=mode.Text,manual=proxy.Text;
            try
            {
                var endpoints=new[]{new Uri(ReleaseUpdate.Api),new Uri("https://github.com/")};
                RouteProfile route=await Task.Run(delegate{return RouteProfile.Select(selectedMode,manual,endpoints);},own.Token);
                ReleaseCandidate current=await Task.Run(delegate{return ReleaseUpdate.Check(route,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(current==null||current.Version!=candidate.Version||current.Digest!=candidate.Digest||current.Size!=candidate.Size||current.Url!=candidate.Url)
                    throw new InvalidOperationException("Release changed. Check again.");
                string path=await Task.Run(delegate{return ReleaseUpdate.DownloadAndStage(candidate,route,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(MessageBox.Show(this,L("Signature and integrity verified. Activate this update? Existing client sessions will not be stopped."),L("VAUMIS update"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)==DialogResult.OK)
                { own.Token.ThrowIfCancellationRequested();UpdateActivation.Activate(candidate,path,own.Token);Close(); }
                else updates.Reset();
            }
            catch(OperationCanceledException){updates.Reset();}
            catch(Exception){updates.Failure();}
            finally
            {
                active=null;own.Dispose();updating=false;
                if(!closing){scan.Enabled=daily.Enabled=readinessButton.Enabled=true;cancel.Enabled=false;RenderUpdate();}
            }
        }
        private void OpenProjectPage()
        {
            // Fixed destination only. No download, installation or update runs automatically.
            try { Process.Start(new ProcessStartInfo("https://github.com/Vaumis/vaumis-dev-launcher/releases") { UseShellExecute = true }); }
            catch (Exception) { Write("Could not open project releases in the browser."); }
        }
        private void Stage(int value, string description)
        {
            progress.Value = value;progress.Invalidate();
            phase.Text = description;
        }
        private void SaveAppearance()
        {
            new AppearancePreferences(theme.Text,uiLanguage,autoUpdates.Checked).Save(AppearancePreferences.DefaultPath());
        }
        private void SavePreferences()
        {
            try
            {
                SaveAppearance();
                new LauncherPreferences(tool.Text, mode.Text, proxy.Text, folder.Text, theme.Text,uiLanguage,autoUpdates.Checked).Save(LauncherPreferences.DefaultPath());
                Write("Preferences saved locally; no account or verification state saved."); MessageBox.Show(this,L("Preferences saved."),L("Settings"));
            }
            catch (Exception) { MessageBox.Show(this,L("Could not save preferences."),L("Settings")); }
        }
        private void RestorePreferences()
        {
            try
            {
                LauncherPreferences p = LauncherPreferences.Load(LauncherPreferences.DefaultPath());
                if (p == null) { RestoreAppearance(); return; }
                tool.SelectedItem = p.Tool; mode.SelectedItem = p.Mode; proxy.Text = p.Proxy; folder.Text = p.Project; theme.SelectedItem = p.Theme;
                language.SelectedIndex=UiLanguage.Index(p.Language);autoUpdates.Checked=p.AutoUpdates;
                Invalidate("Preferences restored. Check the current connection before launching.");
            }
            catch (Exception) { Invalidate("Saved preferences unreadable. Review current settings; no automatic launch."); }
            RestoreAppearance();
        }
        private void RestoreAppearance()
        {
            try
            {
                var a=AppearancePreferences.Load(AppearancePreferences.DefaultPath());
                if(a==null)return;
                theme.SelectedItem=a.Theme;language.SelectedIndex=UiLanguage.Index(a.Language);autoUpdates.Checked=a.AutoUpdates;
            }
            catch(Exception){Write("Appearance preferences unreadable; current defaults retained.");}
        }
        private void ForgetPreferences()
        {
            try { LauncherPreferences.Forget(LauncherPreferences.DefaultPath()); LauncherPreferences.Forget(AppearancePreferences.DefaultPath()); Write("Saved preferences deleted; current form remains unchanged."); MessageBox.Show(this,L("Preferences deleted."),L("Settings")); }
            catch (Exception) { MessageBox.Show(this,L("Could not delete preferences."),L("Settings")); }
        }
        private static void AddRow(TableLayoutPanel grid, int row, string label, Control control)
        {
            if(grid.RowCount<=row){grid.RowCount=row+1;grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));}
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            control.Dock = DockStyle.Fill; control.Margin = new Padding(3,5,3,5); grid.Controls.Add(control, 1, row);
        }
        private void ApplyTheme(Control control, bool dark)
        {
            Color bg = dark ? Color.FromArgb(25,27,30) : Color.FromArgb(245,242,235);
            Color surface = dark ? Color.FromArgb(38,40,44) : Color.FromArgb(234,230,222);
            Color fg = dark ? Color.FromArgb(228,230,233) : Color.FromArgb(35,37,40);
            if (SystemInformation.HighContrast) { bg = SystemColors.Window; surface = SystemColors.Control; fg = SystemColors.WindowText; }
            control.BackColor = control is TextBoxBase || control is ComboBox || control is Button || Object.Equals(control.Tag, "sidebar") || Object.Equals(control.Tag,"card") ? surface : bg;
            control.ForeColor = fg;
            if(control is TextBoxBase)((TextBoxBase)control).BorderStyle=SystemInformation.HighContrast?BorderStyle.Fixed3D:BorderStyle.FixedSingle;
            if(control is WorkspaceProgress){control.BackColor=surface;control.ForeColor=dark?Color.FromArgb(44,151,157):Color.FromArgb(17,109,117);control.Invalidate();}
            if(control is FlowLayoutPanel&&control.Parent!=null&&Object.Equals(control.Parent.Tag,"card"))control.BackColor=surface;
            if(control is Label)
            {
                control.BackColor=Color.Transparent;
                if(Object.Equals(control.Tag,"muted")&&!SystemInformation.HighContrast)
                    control.ForeColor=dark?Color.FromArgb(159,170,181):Color.FromArgb(89,99,105);
            }
            if(control is ComboBox)
            {
                ComboBox combo=(ComboBox)control;
                combo.FlatStyle=FlatStyle.Flat;
                combo.DrawMode=DrawMode.OwnerDrawFixed;
                combo.DrawItem-=DrawComboItem;
                combo.DrawItem+=DrawComboItem;
            }
            if (control is Button)
            {
                var button = (Button)control;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = dark && !SystemInformation.HighContrast ? Color.FromArgb(78,82,88) : SystemColors.ControlDark;
                button.UseVisualStyleBackColor = false;
                if(!SystemInformation.HighContrast)
                {
                    if(Object.Equals(button.Tag,"primary"))
                    {button.BackColor=dark?Color.FromArgb(27,118,125):Color.FromArgb(17,109,117);button.ForeColor=Color.White;button.FlatAppearance.BorderColor=button.BackColor;}
                    if(Object.Equals(button.Tag,"nav")||Object.Equals(button.Tag,"nav-active"))
                    {button.FlatAppearance.BorderSize=0;button.BackColor=Object.Equals(button.Tag,"nav-active")?(dark?Color.FromArgb(48,65,69):Color.FromArgb(207,226,222)):surface;}
                }
            }
            if(control is WorkspaceButton)((WorkspaceButton)control).Dark=dark;
            if(control is WorkspaceCombo)((WorkspaceCombo)control).Dark=dark;
            control.Invalidate();
            foreach (Control child in control.Controls) ApplyTheme(child, dark);
        }
        private void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var combo=(ComboBox)sender;
            bool selected=(e.State & DrawItemState.Selected)!=0 && (e.State & DrawItemState.ComboBoxEdit)==0;
            Color bg=selected?SystemColors.Highlight:combo.BackColor;
            Color fg=selected?SystemColors.HighlightText:combo.ForeColor;
            using(var brush=new SolidBrush(bg)) e.Graphics.FillRectangle(brush,e.Bounds);
            if(e.Index>=0)
                TextRenderer.DrawText(e.Graphics,(combo==language?combo.GetItemText(combo.Items[e.Index]):L(combo.GetItemText(combo.Items[e.Index]))),e.Font,e.Bounds,fg,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }
        private void NetworkChanged(object s, EventArgs e) { SignalChange(); }
        private void PowerChanged(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume || e.Mode == PowerModes.Suspend) SignalChange(); }
        private void SignalChange()
        {
            guard.Invalidate();
            try { if (!closing && IsHandleCreated) BeginInvoke(new Action(delegate { Invalidate("Network or power state changed. Recheck."); ResetUpdate(); })); } catch (InvalidOperationException) { }
        }
        private void Write(string line) { log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + line + Environment.NewLine); }
        private void Invalidate(string reason,bool cancelOperation=true)
        {
            guard.Invalidate(); verifiedRoute = null; verifiedExe = null; verifiedDesktopId = null; verifiedAuth = verifiedDoctor = false;verifiedSearchPath=null; launch.Enabled = false;desktop.Enabled=DesktopAvailable();
            if (cancelOperation&&active != null) active.Cancel();
            status.Text = reason;
            routeSummary.Text=mode.Text+" route • Not verified";
            Stage(0, "Connection not verified");
            RefreshClients();
        }
        private async void BeginScan(bool launchAfterCheck)
        {
            if (active != null || updating) return;
            Invalidate("Checking configured route..."); log.Clear();
            string selectedTool = tool.Text == "Codex CLI" ? "codex" : "claude";
            string selectedMode = mode.Text, manual = proxy.Text, project = folder.Text;
            var own = new CancellationTokenSource();
            active = own; scan.Enabled = daily.Enabled = readinessButton.Enabled = false; cancel.Enabled = true; RenderUpdate();
            long generation = guard.Begin();
            Stage(1, "1 / 6   Locate installed tool");
            try
            {
                var endpoints = selectedTool == "codex" ? new[] { new Uri("https://chatgpt.com/"), new Uri("https://auth.openai.com/") } : new[] { new Uri("https://api.anthropic.com/"), new Uri("https://claude.ai/") };
                if (!Directory.Exists(project)) throw new InvalidOperationException("Choose an existing project directory.");
                string full = Path.GetFullPath(project);
                string searchPath=CliPathGuard.CurrentSearchPath(Environment.GetEnvironmentVariable("PATH"),full);
                string exe = CliPathGuard.ResolveInstalled(selectedTool, full, searchPath,
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                if (exe == null)
                {
                    status.Text = "Client installation not found; no network check was performed.";
                    Stage(0, "Client discovery failed");
                    Write("CLI not found in current or saved PATH and supported user install locations. Review Clients > Official setup. Codex Desktop can be opened separately.");
                    return;
                }
                Write("Installed CLI path selected (publisher not verified).");
                RouteProfile profile = await Task.Run(delegate { return RouteProfile.Select(selectedMode, manual, endpoints); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                Stage(2, "2 / 6   Check selected network route");
                Write(profile.Description + " | Windows curl | TLS verification enabled");
                bool localReady = await Task.Run(delegate { return profile.CheckLocalListener(1500, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if (!localReady) throw new InvalidOperationException("The selected local HTTP proxy is not accepting TCP connections. Start the configured proxy or review its port. No fallback route attempted.");
                foreach (Uri endpoint in endpoints)
                {
                    HttpsProbe result = await Task.Run(delegate { return profile.Probe(endpoint, own.Token); }, own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    Write(endpoint.Host + ": " + result.Detail);
                    if (!result.Reachable)
                    {
                        status.Text = result.Detail;
                        Stage(0, "Endpoint check stopped");
                        Write("No alternate route or automatic retry will be attempted. Consult the provider's official support and access policies if access was denied.");
                        return;
                    }
                }
                Stage(3, "3 / 6   Verify client startup");
                // Probe outside the project. Never send a model prompt or log raw client output.
                ProcessStartInfo psi = CliPathGuard.Create(exe, "--version", false, Environment.SystemDirectory,searchPath);
                profile.Apply(psi);
                ProbeResult version = await Task.Run(delegate { return DiagnosticRunner.Run(psi, 10000, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if (version.TimedOut || version.ExitCode != 0) throw new InvalidOperationException("CLI version check failed.");
                Write("CLI version command completed.");
                Stage(4, "4 / 6   Check local authentication");
                string authCommand = selectedTool == "codex" ? "login status" : "auth status";
                ProcessStartInfo authInfo = CliPathGuard.Create(exe, authCommand, false, Environment.SystemDirectory,searchPath);
                profile.Apply(authInfo);
                ProbeResult auth = await Task.Run(delegate { return DiagnosticRunner.Run(authInfo, 15000, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                bool authOk = !auth.TimedOut && auth.OutputComplete && auth.ExitCode == 0;
                if(selectedTool=="claude")
                {
                    ClaudeAuthState state=ProviderDiagnostics.ClaudeAuth(auth);
                    authOk=state==ClaudeAuthState.Configured;
                    Write(authOk ? "Claude reports local authentication configured; subscription, access eligibility and model readiness are not verified." :
                        state==ClaudeAuthState.SignedOut ? "Claude reports not signed in; consult the official login instructions if eligible." :
                        "Claude authentication status unavailable or unrecognized; no automatic launch.");
                }
                else Write(authOk ? "Official CLI reports local authentication configured." : "Local authentication not confirmed; consult official support if needed.");
                Stage(5, "5 / 6   Provider diagnostics and route recheck");
                bool doctorOk = false;
                if (selectedTool == "codex")
                {
                    Write("Running official Codex network diagnostics...");
                    ProcessStartInfo doctorInfo = CliPathGuard.Create(exe, "doctor --network-only --summary --no-color", false, Environment.SystemDirectory,searchPath);
                    profile.Apply(doctorInfo);
                    ProbeResult doctor = await Task.Run(delegate { return DiagnosticRunner.Run(doctorInfo, 65000, own.Token); }, own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    doctorOk = ProviderDiagnostics.CodexNetworkConfirmed(doctor);
                    Write(doctorOk ? "Codex Doctor reports HTTP and WebSocket healthy." : "Codex Doctor did not confirm both HTTP and WebSocket. See official client diagnostics.");
                }
                string appId = null;
                if (selectedTool == "codex" && selectedMode != "Manual")
                {
                    Write("Discovering registered Codex Desktop package...");
                    try
                    {
                        ProbeResult discovery = await Task.Run(delegate { return DiagnosticRunner.Run(DesktopActivation.Discovery(), 15000, own.Token); }, own.Token);
                        appId = DesktopActivation.SelectId(discovery);
                        Write(appId == null ? "Supported Desktop registration not confirmed." : "Supported Desktop registration found; activation does not verify connectivity.");
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception) { Write("Desktop discovery unavailable; CLI is unaffected."); }
                }
                else if (selectedTool == "codex") Write("Desktop disabled for manual proxy: Windows activation cannot promise scoped environment inheritance.");
                own.Token.ThrowIfCancellationRequested();
                RouteProfile current = await Task.Run(delegate { return RouteProfile.Select(selectedMode, manual, endpoints); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if (!profile.SameRoute(current)) throw new InvalidOperationException("Configured route changed during diagnostics. Recheck before launch.");
                if (!guard.TryComplete(generation)) throw new OperationCanceledException();
                verifiedRoute = profile; verifiedSearchPath=searchPath;verifiedExe = exe; verifiedFolder = full; verifiedDesktopId = appId; verifiedAuth = authOk; verifiedDoctor = doctorOk;
                launch.Enabled = false; // RenderUpdate exposes explicit troubleshooting only when idle and fresh.
                routeSummary.Text=selectedMode+" route • Checks completed";
                RefreshClients();
                desktop.Enabled=DesktopAvailable();
                status.Text = (selectedTool == "codex" && doctorOk ? "Codex network checks passed. " : "HTTPS reachable; tool network readiness not fully verified. ") +
                    (authOk ? "Local auth configured. " : "Auth not confirmed. ") + "No model request was sent.";
                Stage(6, "6 / 6   Checks finished - review status");
                Write("Connection check expires in 120 seconds. No raw authentication output was logged.");
                if (launchAfterCheck && !closing)
                {
                    if (DailyLaunchPolicy.CanLaunchAfterCheck(selectedTool, guard.IsFresh(), authOk, doctorOk)) LaunchVerified();
                    else Write("Automatic launch withheld: required checks not confirmed. Review the results.");
                }
            }
            catch (OperationCanceledException) { if (!closing) { status.Text = "Check cancelled or invalidated. Verify again."; Stage(0, "Cancelled"); } }
            catch (Exception ex) { if (!closing) { string detail=ex is InvalidOperationException || ex is ArgumentException ? ex.Message : "Diagnostic error: " + ex.GetType().Name; status.Text=detail; Stage(0, "Check failed"); Write(detail); } }
            finally
            {
                active = null; own.Dispose();
                if (!closing) { scan.Enabled = daily.Enabled = readinessButton.Enabled = true; cancel.Enabled = false; RenderUpdate(); }
            }
        }
        internal static bool OfflineSmokeTest()
        {
            var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            if(NextUpdateCheck(now,false,true,true)!=DateTime.MaxValue||
                NextUpdateCheck(now,true,true,false)!=now.AddMinutes(25)||
                NextUpdateCheck(now,true,false,false)!=now.AddHours(12)||
                NextUpdateCheck(now,true,false,true)!=now.AddMinutes(15))return false;
            using (Dashboard d = new Dashboard(true))
            {
                d.PerformLayout();
                if(d.updateButton.Enabled||d.pages.Count!=4)return false;
                foreach(string page in new[]{"Connection","Clients","Settings","Home"})d.ShowPage(page);
                if(d.currentPage!="Home"||d.updateButton.Enabled)return false;
                d.updates.Result(new ReleaseCandidate(new Version(9,0,0,0),"fixture",new string('a',64),1),false);
                d.RenderUpdate();if(d.updateButton.Enabled||!d.updateStatus.Text.Contains("trusted publisher"))return false;
                d.updates.Result(null,true);d.RenderUpdate();if(d.updateButton.Enabled||!d.updateStatus.Text.Contains("No newer"))return false;
                d.ResetUpdate();
                if(d.previewDownload.Enabled)return false;
                string noticeJson="{\"channel\":\"unsigned-preview\",\"version\":\"99.0.0\",\"sha256\":\""+new string('a',64)+"\",\"source_commit\":\""+new string('b',40)+"\",\"run_id\":123,\"artifact_id\":456,\"expires_utc\":\""+DateTime.UtcNow.AddHours(2).ToString("yyyy-MM-ddTHH:mm:ss'Z'",System.Globalization.CultureInfo.InvariantCulture)+"\"}";
                d.previewNotice=PreviewNotice.Parse(noticeJson,ReleaseUpdate.Current,DateTime.UtcNow);
                d.previewCheckedUtc=DateTime.UtcNow;d.previewSummary="Unsigned preview available: 99.0.0";d.RenderUpdate();
                if(!d.previewDownload.Enabled||!d.updateAlert.Enabled||d.updateButton.Enabled||!d.previewDetails.Text.Contains(new string('a',64)))return false;
                d.ShowPage("Settings");d.ShowSettingsSection("Software updates");
                if(d.settingsSection!="Software updates"||d.settingsSections.Count!=4||d.settingsTabs.Count!=4)return false;
                d.updating=true;d.RenderUpdate();if(d.previewDownload.Enabled)return false;d.updating=false;
                d.previewCheckedUtc=DateTime.UtcNow.AddMinutes(-31);d.RenderUpdate();if(d.previewDownload.Enabled)return false;
                d.ResetUpdate();if(d.previewDownload.Enabled||d.updateAlert.Enabled)return false;
                d.language.SelectedIndex=1;
                if(d.navigation["Settings"].Text!="تنظیمات"||d.pageHost.RightToLeft!=RightToLeft.Yes||d.log.RightToLeft!=RightToLeft.No||d.updateButton.Enabled)return false;
                d.language.SelectedIndex=2;
                if(d.navigation["Settings"].Text!="Einstellungen"||d.pageHost.RightToLeft!=RightToLeft.No)return false;
                d.ShowSettingsSection("Appearance");
                foreach(string code in UiLanguage.LanguageCodes())
                {
                    d.language.SelectedIndex=UiLanguage.Index(code);
                    if(d.uiLanguage!=code||d.pageHost.RightToLeft!=(UiLanguage.IsRtl(code)?RightToLeft.Yes:RightToLeft.No)||d.updateButton.Enabled)return false;
                    if(d.navigation["Settings"].Text!=UiLanguage.Translate(code,"Settings"))return false;
                }
                d.language.SelectedIndex=0;
                if(d.navigation["Settings"].Text!="Settings"||d.updateButton.Text!="Update")return false;
                d.autoUpdates.Checked=false;
                if(d.nextAutomaticCheck!=DateTime.MaxValue)return false;
                using(var background=new CancellationTokenSource())
                {
                    d.updateCheck=background;d.RenderUpdate();
                    if(!d.daily.Enabled||!d.scan.Enabled||!d.desktop.Enabled||d.checkUpdate.Enabled)return false;
                    d.Invalidate("Synthetic tool change");if(background.IsCancellationRequested)return false;
                    d.ResetUpdate();if(!background.IsCancellationRequested)return false;
                    d.updateCheck=null;d.RenderUpdate();
                }
                using(var pending=new CancellationTokenSource())
                {
                    d.active=pending;d.updating=true;d.Invalidate("Synthetic lease expiry",false);
                    if(pending.IsCancellationRequested)return false;
                    d.Invalidate("Synthetic route change");if(!pending.IsCancellationRequested)return false;
                    d.active=null;d.updating=false;d.RenderUpdate();
                }
                if (d.launch.Enabled || !d.desktop.Enabled || d.cancel.Enabled || d.proxy.Enabled) return false;
                d.mode.SelectedIndex = 1;
                if (!d.proxy.Enabled || d.launch.Enabled || d.desktop.Enabled) return false;
                d.mode.SelectedIndex = 2;
                if (d.proxy.Enabled || d.launch.Enabled) return false;
                d.theme.SelectedIndex = 1;
                if (!SystemInformation.HighContrast && d.BackColor != Color.FromArgb(245,242,235)) return false;
                d.theme.SelectedIndex = 0;
                if (!SystemInformation.HighContrast && d.BackColor != Color.FromArgb(25,27,30)) return false;
                d.Size = new Size(820,600); d.PerformLayout();
                d.Stage(4, "Synthetic check");
                if (d.progress.Value != 4) return false;
                d.Invalidate("Synthetic invalidation");
                if (d.progress.Value != 0 || !d.daily.Enabled) return false;
                if(d.launch.Enabled||!d.desktop.Enabled||d.cancel.Enabled)return false;
                return UserActionSmokeTest();
            }
        }
        private static bool UserActionSmokeTest()
        {
            int check=0,checkAndLaunch=0,open=0;
            using(var d=new Dashboard(true,delegate(bool run){if(run)checkAndLaunch++;else check++;},delegate{open++;}))
            {
                d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-2000,-2000);
                d.Show();Application.DoEvents();d.ShowPage("Home");
                if(!d.ShowIcon||d.Icon==null||!d.daily.Visible||!d.scan.Visible||!d.daily.Enabled||!d.scan.Enabled)return false;
                d.daily.PerformClick();d.scan.PerformClick();
                if(checkAndLaunch!=1||check!=1||d.launch.Enabled)return false;
                long generation=d.guard.Begin();
                if(!d.guard.TryComplete(generation))return false;
                d.verifiedRoute=new RouteProfile(null);d.verifiedExe="synthetic";d.verifiedAuth=false;d.verifiedDoctor=false;
                d.RenderUpdate();
                if(!d.launch.Enabled)return false;
                d.launch.PerformClick();if(open!=1)return false;
                d.ShowPage("Connection");
                if(!d.mode.Visible||!d.folder.Visible)return false;
                d.ShowPage("Settings");d.ShowSettingsSection("Software updates");
                if(!d.checkUpdate.Visible||!d.checkUpdate.Enabled)return false;
                d.Invalidate("Synthetic invalidation");if(d.launch.Enabled)return false;
                d.Close();return true;
            }
        }
        private bool DesktopAvailable()
        {return !closing&&active==null&&!updating&&(mode.Text=="System"||mode.Text=="Direct");}
        private async void OpenDesktop()
        {
            if(!DesktopAvailable())return;
            if(MessageBox.Show(this,L("Windows opens the registered Codex app using its own network settings. The launcher cannot verify Desktop proxy inheritance, login or connection. Existing sessions are not restarted. Open the app?"),L("Open Codex Desktop"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            if(!DesktopAvailable())return;
            var own=new CancellationTokenSource();active=own;
            scan.Enabled=daily.Enabled=readinessButton.Enabled=false;cancel.Enabled=true;RenderUpdate();
            try
            {
                ProbeResult result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(closing||mode.Text=="Manual")return;
                string id=DesktopActivation.SelectId(result);
                if(id==null)
                {
                    MessageBox.Show(this,L("Desktop verification expired or unavailable."),L("Open Codex Desktop"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
                DesktopActivation.Request(id);
                status.Text="Windows accepted Desktop activation. Actual Desktop connection remains unverified.";
                MessageBox.Show(this,L(status.Text),L("Open Codex Desktop"));
            }
            catch(OperationCanceledException){}
            catch(Exception){if(!closing)MessageBox.Show(this,L("Desktop activation failed. Use the official Start menu."),L("Open Codex Desktop"));}
            finally
            {
                active=null;own.Dispose();
                if(!closing){scan.Enabled=daily.Enabled=readinessButton.Enabled=true;cancel.Enabled=false;RenderUpdate();}
            }
        }
        private void Launch()
        {
            if(active!=null||updating)return;
            string selectedTool = tool.Text == "Codex CLI" ? "codex" : "claude";
            if (!DailyLaunchPolicy.CanLaunchAfterCheck(selectedTool, guard.IsFresh(), verifiedAuth, verifiedDoctor))
            {
                if (!guard.IsFresh()) { Invalidate("Check expired. Verify again."); return; }
                if (MessageBox.Show(this,L("Required checks are not confirmed. Open the official CLI for manual troubleshooting only?"),L("Unconfirmed readiness"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            }
            LaunchVerified();
        }
        private void LaunchVerified()
        {
            if (verifiedRoute == null || !guard.IsFresh()) { Invalidate("Check expired. Verify again."); return; }
            try
            {
                ProcessStartInfo psi = CliPathGuard.Create(verifiedExe, "", true, verifiedFolder,verifiedSearchPath);
                verifiedRoute.Apply(psi);
                if (!guard.IsFresh()) { Invalidate("Network changed. Verify again."); return; }
                DiagnosticRunner.StartInteractive(psi);
                status.Text = "CLI process started. Actual account and model status are shown by the official client.";
                Write("CLI start requested; existing sessions not modified.");
            }
            catch { Invalidate("CLI could not be started. Verify again."); }
        }
    }
    internal static class Program
    {
        [STAThread] private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 1 && args[0] == "--self-test")
            {
                if (!RouteProfile.IsReachableStatus(401) || RouteProfile.IsReachableStatus(403)) return 1;
                return Dashboard.OfflineSmokeTest() ? 0 : 2;
            }
            Application.Run(new Dashboard());
            return 0;
        }
    }
}

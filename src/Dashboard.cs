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
        private Label proxyLabel;
        private readonly WorkspaceButton chooseCodex=new WorkspaceButton{Text="Codex",Provider="OpenAI",Glyph="Clients"},chooseClaude=new WorkspaceButton{Text="Claude Code",Provider="Anthropic",Glyph="Claude"};
        private readonly WorkspaceButton cancelDetails=new WorkspaceButton{Text="Cancel"},quickTheme=new WorkspaceButton{Text="Switch theme",Glyph="Theme"};
        private readonly Label readinessSummary=new Label(),homeSession=new Label(),diagnosticStatus=new Label();
        private readonly Label activityOwner=new Label(),activityStep=new Label(),activityElapsed=new Label();
        private readonly WorkspaceProgress activityProgress=new WorkspaceProgress();
        private readonly WorkspaceButton repairDetails=new WorkspaceButton{Text="Repair and recheck",Glyph="Check"};
        private readonly Stopwatch activityClock=new Stopwatch();
        private string activityClient;
        private bool activityRunning,activityIsCli;
        private long activityLastHeartbeat;
        private readonly WorkspaceButton reportIssue=new WorkspaceButton{Text="Diagnostic details"};
        private readonly WorkspaceButton desktopHome=new WorkspaceButton{Text="Open Codex Desktop",Glyph="Launch"},desktopCheck=new WorkspaceButton{Text="Check environment",Glyph="Check"},codexOpen=new WorkspaceButton{Text="Open selected client",Glyph="Launch"},claudeCheck=new WorkspaceButton{Text="Check environment",Glyph="Check"},claudeOpen=new WorkspaceButton{Text="Open selected client",Glyph="Launch"};
        private string desktopRegistration,desktopTone="neutral";
        private string desktopEvidence="Desktop found; connection not verified.";
        private bool desktopRepairSuggested;
        private readonly WorkspaceButton desktopRepair=new WorkspaceButton{Text="Windows app repair"};
        private readonly WorkspaceButton desktopDetailsCheck=new WorkspaceButton{Text="Check Codex Desktop",Glyph="Check"},desktopDetailsOpen=new WorkspaceButton{Text="Open Codex Desktop",Glyph="Launch"};
        private WorkspaceCard openAiActions,anthropicActions;
        private readonly Label desktopStateText=new Label(),codexStateText=new Label(),claudeStateText=new Label();
        private readonly WorkspaceButton missingClientSetup=new WorkspaceButton{Text="Official setup"},repairNow=new WorkspaceButton{Text="Repair and recheck",Glyph="Check"},installClaude=new WorkspaceButton{Text="Install Claude Code",Glyph="Launch"},installClaudeDetails=new WorkspaceButton{Text="Install Claude Code"};
        private bool desktopChecking;
        private readonly Label desktopHint=new Label();
        private readonly bool offlineMode;
        private bool inventoryRunning,inventoryKnown,inventoryCodex,inventoryClaude,launchPending;
        private int inventoryGeneration,networkNotificationPending;
        private DateTime inventoryDue=DateTime.MaxValue;
        private string connectionTone="neutral";
        private sealed class ClientCheck
        {
            internal readonly RouteSessionGuard Guard=new RouteSessionGuard(120000);
            internal RouteProfile Route;
            internal string Exe,Folder,SearchPath,Stage="Ready to check",Status="Check the selected environment to begin.";
            internal bool Auth,Doctor,WebsiteWarning,RepairEligible;
            internal int Progress,LaunchGeneration;
            internal CancellationTokenSource SessionWatch;
            internal string Session="No session started by this launcher.";
            internal void Reset(){Guard.Invalidate();Route=null;Exe=Folder=SearchPath=null;Auth=Doctor=WebsiteWarning=RepairEligible=false;Stage="Connection not verified";Progress=0;Status="Check the selected environment to begin.";}
        }
        private readonly ClientCheck codexState=new ClientCheck(),claudeState=new ClientCheck();
        private ClientCheck CurrentCheck {get{return tool.SelectedIndex==1?claudeState:codexState;}}
        private string checkStage {get{return CurrentCheck.Stage;}set{CurrentCheck.Stage=value;}}
        private Icon smallWindowIcon,largeWindowIcon;
        private readonly Label status = new Label(), phase = new Label(), navTitle = new Label(), routeHint=new Label(), sessionStatus=new Label();
        private readonly WorkspaceProgress progress = new WorkspaceProgress();
        private readonly Button scan = new WorkspaceButton(), launch = new WorkspaceButton(), cancel = new WorkspaceButton(), browse = new WorkspaceButton(), desktop = new WorkspaceButton(), daily = new WorkspaceButton(), save = new WorkspaceButton(), forget = new WorkspaceButton();
        private RouteSessionGuard guard {get{return CurrentCheck.Guard;}}
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private CancellationTokenSource active, updateCheck;
        private RouteProfile verifiedRoute {get{return CurrentCheck.Route;}set{CurrentCheck.Route=value;}}
        private string verifiedExe {get{return CurrentCheck.Exe;}set{CurrentCheck.Exe=value;}}
        private string verifiedFolder {get{return CurrentCheck.Folder;}set{CurrentCheck.Folder=value;}}
        private string verifiedSearchPath {get{return CurrentCheck.SearchPath;}set{CurrentCheck.SearchPath=value;}}
        private volatile bool closing;
        private bool verifiedAuth {get{return CurrentCheck.Auth;}set{CurrentCheck.Auth=value;}}
        private bool verifiedDoctor {get{return CurrentCheck.Doctor;}set{CurrentCheck.Doctor=value;}}
        private bool verifiedWebsiteWarning {get{return CurrentCheck.WebsiteWarning;}set{CurrentCheck.WebsiteWarning=value;}}
        private bool updating;
        private readonly PackageChannel packageChannel=PackageIdentity.Detect();
        private readonly Button updateButton = new WorkspaceButton(), readinessButton = new WorkspaceButton(), installPreview=new WorkspaceButton();
        private readonly UpdateStatus updates=new UpdateStatus();
        private readonly Button checkUpdate=new WorkspaceButton(), storeUpdate=new WorkspaceButton(), refreshClients=new WorkspaceButton();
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
        private readonly CheckBox autoRepair=new CheckBox{Text="Automatic Codex repair (official npm; may download)",AutoSize=true,Checked=false};
        private readonly CheckBox autoRepairClaude=new CheckBox{Text="Automatic Claude Code repair (official npm; may download)",AutoSize=true,Checked=false};
        private bool restoringRepair;
        private readonly CheckBox autoUpdates=new CheckBox{Text="Automatic release checks",AutoSize=true,Checked=true};
        internal Dashboard() : this(false) { }
        private Dashboard(bool offline,Action<bool> scanOverride=null,Action launchOverride=null,Action desktopOverride=null)
        {
            offlineMode=offline;
            Text = "VAUMIS Dev Launcher | " + ReleaseUpdate.Current.ToString(3) + " Preview";
            // Load the actual approved mark directly from this assembly, not the shell icon cache.
            using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("VAUMIS.Launcher.ico"))
            {
                if(stream==null)throw new InvalidOperationException("Embedded VAUMIS icon missing.");
                using(var mark=new Icon(stream,48,48))Icon=(Icon)mark.Clone();
            }
            using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("VAUMIS.Launcher.ico"))
            {using(var mark=new Icon(stream,SystemInformation.SmallIconSize))smallWindowIcon=(Icon)mark.Clone();}
            using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("VAUMIS.Launcher.ico"))
            {using(var mark=new Icon(stream,SystemInformation.IconSize))largeWindowIcon=(Icon)mark.Clone();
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
            var brand=new WorkspaceBrand{Size=new Size(40,40),Margin=new Padding(5,0,0,8)};
            var brandRow=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,8),Tag="sidebar"};
            brand.Margin=new Padding(2,0,6,0);brand.Size=new Size(34,34);brandRow.Controls.Add(brand);
            navTitle.Text="VAUMIS";navTitle.Font=new Font("Segoe UI Semibold",17F);navTitle.AutoSize=true;navTitle.Margin=new Padding(0,5,0,0);
            brandRow.Controls.Add(navTitle);nav.Controls.Add(brandRow);
            nav.Controls.Add(new Label{Text="DEV LAUNCHER",AutoSize=true,Margin=new Padding(3,0,3,24),Tag="muted"});
            foreach(string name in new[]{"Home","Connection","Clients","Settings"})
            {
                string pageName=name;
                var b=new WorkspaceButton{Text=name,Glyph=name,Size=new Size(156,42),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,0,0),Tag="nav",Margin=new Padding(2,2,2,2)};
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
            ((WorkspaceButton)daily).Glyph="Launch";((WorkspaceButton)scan).Glyph="Check";
            save.Text="Save preferences";forget.Text="Forget preferences";
            browse.Text="Browse";browse.AutoSize=true;browse.MinimumSize=new Size(122,0);browse.Padding=new Padding(8,2,8,2);
            var home=NewPage("Home","Ready to build.","Choose your tool and start developing.");
            // One canonical tool selection; native accessible buttons are the visible selection surface.
            tool.Visible=false;tool.TabStop=false;home.Controls.Add(tool,0,home.RowCount++);home.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var choices=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Dock=DockStyle.Top,Margin=new Padding(0,0,0,16)};
            choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            foreach(var choice in new[]{chooseCodex,chooseClaude}){choice.Dock=DockStyle.Fill;choice.Height=112;choice.MinimumSize=new Size(0,112);choice.Font=new Font("Segoe UI Semibold",13F);choice.Margin=new Padding(3);choice.AccessibleName=choice.Text+" — "+choice.Provider;}
            choices.Controls.Add(chooseCodex,0,0);choices.Controls.Add(chooseClaude,1,0);
            chooseCodex.Click+=delegate{if(active==null&&!updating)tool.SelectedIndex=0;};chooseClaude.Click+=delegate{if(active==null&&!updating)tool.SelectedIndex=1;};
            AddWide(home,choices);
            ConfigureLabel(selectedClient,"Installation not checked.");selectedClient.Tag="muted";
            var routeCard=Card();
            var project=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(0)};
            project.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));project.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folder.Dock=DockStyle.Fill;project.Controls.Add(folder,0,0);project.Controls.Add(browse,1,0);
            AddRow(routeCard,routeCard.RowCount,"Project",project);
            AddRow(routeCard,routeCard.RowCount,"Route",mode);
            proxyLabel=AddRow(routeCard,routeCard.RowCount,"HTTP proxy",proxy);
            routeHint.AutoSize=true;routeHint.Tag="muted";routeHint.MaximumSize=new Size(620,0);routeHint.Margin=new Padding(3,2,3,4);AddWide(routeCard,routeHint);
            AddWide(home,routeCard);
            ConfigureLabel(routeSummary,"System route");
            ConfigureLabel(status,"Check the selected environment to begin.");status.Font=new Font("Segoe UI Semibold",10F);AddWide(home,status);
            ConfigureLabel(readinessSummary,"Ready to check");readinessSummary.Tag="muted";AddWide(home,readinessSummary);
            ConfigureLabel(homeSession,"");homeSession.Tag="muted";homeSession.Visible=false;AddWide(home,homeSession);
            phase.AutoSize=true;phase.Margin=new Padding(3,2,3,2);phase.Text="Ready to check";phase.Tag="muted";
            progress.Minimum=0;progress.Maximum=6;progress.Value=0;progress.Height=6;progress.MinimumSize=new Size(0,6);progress.Dock=DockStyle.Top;progress.AccessibleName="Connection check progress";AddWide(home,progress);
            ConfigureLabel(sessionStatus,"No session started by this launcher.");sessionStatus.Tag="muted";
            daily.Text="Check environment";((WorkspaceButton)daily).Glyph="Check";daily.Tag="secondary";
            openAiActions=ToolGroup(4);
            AddToolRow(openAiActions,0,"Codex Desktop",desktopCheck,desktopHome);
            AddToolState(openAiActions,1,desktopStateText);
            AddToolRow(openAiActions,2,"Codex CLI",daily,codexOpen);
            AddToolState(openAiActions,3,codexStateText);
            AddWide(home,openAiActions);
            anthropicActions=ToolGroup(2);
            AddToolRow(anthropicActions,0,"Claude Code",claudeCheck,claudeOpen);
            AddToolState(anthropicActions,1,claudeStateText);
            AddWide(home,anthropicActions);
            missingClientSetup.Click+=delegate{OpenSetup(tool.SelectedIndex==1?"claude":"codex");};missingClientSetup.Visible=false;repairNow.Visible=false;repairNow.Click+=delegate{RequestRepair();};installClaude.Visible=false;installClaude.Click+=delegate{InstallMissingClaude();};AddWide(home,Actions(repairNow,installClaude,missingClientSetup));
            desktopCheck.Click+=delegate{CheckDesktop();};
            claudeCheck.Click+=delegate{if(active!=null||updating||launchPending)return;tool.SelectedIndex=1;if(scanOverride!=null)scanOverride(false);else BeginScan(true);};
            codexOpen.Click+=delegate{if(!codexOpen.Enabled)return;tool.SelectedIndex=0;if(launch.Enabled){if(launchOverride!=null)launchOverride();else Launch();}};
            claudeOpen.Click+=delegate{if(!claudeOpen.Enabled)return;tool.SelectedIndex=1;if(launch.Enabled){if(launchOverride!=null)launchOverride();else Launch();}};
            desktopHome.Click+=delegate{if(!DesktopAvailable())return;if(desktopOverride!=null)desktopOverride();else OpenDesktop(true);};
            ConfigureLabel(desktopHint,"Desktop uses its own network settings. CLI checks are separate.");desktopHint.Tag="muted";AddWide(home,desktopHint);
            cancel.Dock=DockStyle.Top;cancel.Visible=false;cancel.Margin=new Padding(3,2,3,4);AddWide(home,cancel);
            var connectionLink=reportIssue;connectionLink.Click+=delegate{ShowPage("Connection");};
            var advancedLink=new WorkspaceButton{Text="Advanced settings"};advancedLink.Click+=delegate{ShowPage("Settings");ShowSettingsSection("Privacy and diagnostics");};
            quickTheme.Click+=delegate{theme.SelectedIndex=theme.SelectedIndex==0?1:0;};
            AddWide(home,Actions(connectionLink,advancedLink,quickTheme));
            var routes=NewPage("Connection","Connection","");
            var live=Card();AddTitle(live,"Live diagnostic activity");
            ConfigureLabel(activityOwner,"Not checked");activityOwner.Font=new Font("Segoe UI Semibold",11F);
            ConfigureLabel(activityElapsed,"00:00");activityElapsed.Tag="muted";
            var activityHeader=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Top,WrapContents=false};activityHeader.Controls.Add(activityOwner);activityHeader.Controls.Add(activityElapsed);AddWide(live,activityHeader);
            ConfigureLabel(activityStep,"Ready to check");AddWide(live,activityStep);
            activityProgress.Minimum=0;activityProgress.Maximum=6;activityProgress.Height=6;activityProgress.MinimumSize=new Size(0,6);activityProgress.Dock=DockStyle.Top;activityProgress.Visible=false;activityProgress.AccessibleName="Connection check progress";AddWide(live,activityProgress);
            var summaryCard=Card();AddTitle(summaryCard,"Connection summary");AddWide(summaryCard,selectedClient);AddWide(summaryCard,routeSummary);AddWide(summaryCard,phase);AddWide(summaryCard,sessionStatus);
            ConfigureLabel(diagnosticStatus,"Check the selected environment to begin.");AddWide(summaryCard,diagnosticStatus);
            cancelDetails.Click+=delegate{CancelCurrentCheck();};cancelDetails.Visible=false;
            repairDetails.Click+=delegate{RequestRepair();};repairDetails.Visible=false;
            desktopDetailsCheck.Click+=delegate{CheckDesktop();};desktopDetailsOpen.Click+=delegate{if(desktopOverride!=null)desktopOverride();else OpenDesktop(true);};
            desktopRepair.Visible=false;desktopRepair.Click+=delegate{OpenDesktopRepair();};
            AddWide(live,Actions(desktopDetailsCheck,desktopDetailsOpen,desktopRepair));
            installClaudeDetails.Visible=false;installClaudeDetails.Click+=delegate{InstallMissingClaude();};
            AddWide(live,Actions(scan,launch,repairDetails,installClaudeDetails,cancelDetails));AddWide(routes,live);
            var details=Card();AddTitle(details,"Diagnostic details");
            log.Multiline=true;log.ReadOnly=true;log.ScrollBars=RichTextBoxScrollBars.Vertical;log.Height=280;log.Dock=DockStyle.Top;log.Font=new Font("Consolas",10F);log.AccessibleName="Sanitized diagnostic activity";
            AddWide(details,log);
            var homeLink=new WorkspaceButton{Text="Home"};homeLink.Click+=delegate{ShowPage("Home");};
            var copyReport=new WorkspaceButton{Text="Copy diagnostic report"};
            copyReport.Click+=delegate{try{if(log.TextLength>0){Clipboard.SetText(log.Text);copyReport.Text="Report copied";}}catch(System.Runtime.InteropServices.ExternalException){copyReport.Text="Copy unavailable";}};
            log.TextChanged+=delegate{copyReport.Enabled=log.TextLength>0;if(sourceText.ContainsKey(copyReport)&&sourceText[copyReport]!="Copy diagnostic report")copyReport.Text="Copy diagnostic report";};copyReport.Enabled=false;
            var saveReport=new WorkspaceButton{Text="Save diagnostic report"};saveReport.Enabled=false;
            log.TextChanged+=delegate{saveReport.Enabled=log.TextLength>0;};
            saveReport.Click+=delegate{using(var dialog=new SaveFileDialog{Filter="Text report (*.txt)|*.txt",FileName="VAUMIS-diagnostics.txt",OverwritePrompt=true}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;try{File.WriteAllText(dialog.FileName,log.Text,System.Text.Encoding.UTF8);saveReport.Text="Report saved";}catch(IOException){saveReport.Text="Could not save report";}catch(UnauthorizedAccessException){saveReport.Text="Could not save report";}}};
            AddWide(details,Actions(copyReport,saveReport,homeLink));AddWide(routes,details);AddWide(routes,summaryCard);

            var clients=NewPage("Clients","Development clients","Local installation is separate from sign-in and service access.");
            var codex=Card();AddTitle(codex,"Codex CLI");ConfigureLabel(codexCard,"Installation not checked.");AddWide(codex,codexCard);
            var useCodex=new WorkspaceButton{Text="Select Codex"};useCodex.Click+=delegate{if(active==null&&!updating&&!launchPending){tool.SelectedIndex=0;ShowPage("Home");}};
            var codexGuide=new WorkspaceButton{Text="Official setup"};codexGuide.Click+=delegate{OpenSetup("codex");};AddWide(codex,Actions(useCodex,codexGuide,desktop));AddWide(clients,codex);
            var claude=Card();AddTitle(claude,"Claude Code");ConfigureLabel(claudeCard,"Installation not checked.");AddWide(claude,claudeCard);
            var useClaude=new WorkspaceButton{Text="Select Claude Code"};useClaude.Click+=delegate{if(active==null&&!updating&&!launchPending){tool.SelectedIndex=1;ShowPage("Home");}};
            var claudeGuide=new WorkspaceButton{Text="Official setup"};claudeGuide.Click+=delegate{OpenSetup("claude");};AddWide(claude,Actions(useClaude,claudeGuide));AddWide(clients,claude);
            refreshClients.Text="Refresh local inventory";refreshClients.Click+=delegate{RequestInventory();};AddWide(clients,Actions(refreshClients));
            var settings=NewPage("Settings","Settings","Personalize the workspace. Preferences are saved only on request.");
            var tabButtons=new List<Button>();
            foreach(string key in new[]{"Appearance","Software updates","Privacy and diagnostics","Install preview"})
            {
                string section=key;
                var tab=new WorkspaceButton{Text=key,Tag="nav",TextAlign=ContentAlignment.MiddleCenter};
                tab.Click+=delegate{ShowSettingsSection(section);};settingsTabs.Add(section,tab);tabButtons.Add(tab);
            }
            AddWide(settings,Actions(tabButtons.ToArray()));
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
            AddWide(ready,autoRepair);AddWide(ready,autoRepairClaude);
            readinessButton.Text="Create local report";readinessButton.Click+=delegate{ShowDeviceReadiness();};AddWide(ready,Actions(readinessButton));AddWide(settings,ready);
            var install=Card();AddTitle(install,"Install preview");
            var installHint=new Label{Tag="muted"};ConfigureLabel(installHint,"Install the current unsigned preview for your Windows account. A matching checksum is not a publisher signature.");AddWide(install,installHint);
            installPreview.Text="Install preview";installPreview.Click+=delegate{InstallCurrentPreview();};AddWide(install,Actions(installPreview));AddWide(settings,install);
            var preferences=Card();AddTitle(preferences,"Local preferences");
            var saveAppearance=new WorkspaceButton{Text="Save appearance"};saveAppearance.Click+=delegate{try{SaveAppearance();MessageBox.Show(this,L("Preferences saved."),L("Settings"));}catch(Exception){MessageBox.Show(this,L("Could not save preferences."),L("Settings"));}};
            AddWide(preferences,Actions(saveAppearance,save,forget));AddWide(settings,preferences);
            settingsSections.Add("Appearance",new Control[]{appearance,preferences});settingsSections.Add("Software updates",new Control[]{releaseCard});settingsSections.Add("Privacy and diagnostics",new Control[]{ready});settingsSections.Add("Install preview",new Control[]{install});
            RegisterText(this);
            status.TextChanged+=delegate{if(!translating){string value;if(sourceText.TryGetValue(status,out value)){CurrentCheck.Status=value;diagnosticStatus.Text=value;}}};
            sessionStatus.TextChanged+=delegate{if(!translating){string value;if(sourceText.TryGetValue(sessionStatus,out value))CurrentCheck.Session=value;RenderWorkspaceState();}};
            ShowSettingsSection("Appearance");
            language.SelectedIndexChanged+=delegate{SetLanguage(UiLanguage.CodeAt(language.SelectedIndex));};
            autoUpdates.CheckedChanged+=delegate{nextAutomaticCheck=autoUpdates.Checked?DateTime.UtcNow.AddSeconds(3):DateTime.MaxValue;};
            ShowPage("Home");RenderUpdate();
            tool.AccessibleName = "AI development client"; mode.AccessibleName = "Network route";
            folder.AccessibleName = "Project directory"; theme.AccessibleName = "Color theme";
            launch.Enabled = cancel.Enabled = false;desktop.Enabled=DesktopAvailable();
            scan.Click += delegate { if(scanOverride!=null)scanOverride(false);else BeginScan(true); }; daily.Click += delegate { if(active!=null||updating||launchPending)return;tool.SelectedIndex=0;if(scanOverride!=null)scanOverride(false);else BeginScan(); };
            save.Click += delegate { SavePreferences(); }; forget.Click += delegate { ForgetPreferences(); }; cancel.Click += delegate { CancelCurrentCheck(); };
            launch.Click += delegate { if(launchOverride!=null)launchOverride();else Launch(); };
            desktop.Click += delegate { OpenDesktop(false); };
            browse.Click += delegate { using (var d = new FolderBrowserDialog()) { if (d.ShowDialog(this) == DialogResult.OK) folder.Text = d.SelectedPath; } };
            tool.SelectedIndexChanged += delegate { progress.Value=CurrentCheck.Progress;progress.Invalidate();phase.Text=CurrentCheck.Stage;status.Text=CurrentCheck.Status;sessionStatus.Text=CurrentCheck.Session;routeSummary.Text=mode.Text+" route • "+(guard.IsFresh()?"Checks completed":"Not verified");RefreshClients();RenderUpdate(); };
            mode.SelectedIndexChanged += delegate { proxy.Enabled = mode.Text == "Manual"; Invalidate("Route changed."); ResetUpdate(); };
            proxy.TextChanged += delegate { Invalidate("Proxy changed."); ResetUpdate(); }; folder.TextChanged += delegate { Invalidate("Project changed.",!updating);RequestInventory(); };
            theme.SelectedIndexChanged += delegate { ApplyTheme(this, theme.Text == "Dark"); ApplyTitleBar(); };
            ApplyTheme(this, true);
            timer.Interval = 1000;
            timer.Tick += delegate
            {
                if(activityRunning)RenderActivityClock();
                if(!inventoryRunning&&DateTime.UtcNow>=inventoryDue)RunInventory();
                bool expired=false;foreach(var state in new[]{codexState,claudeState})if(state.Route!=null&&!state.Guard.IsFresh()){state.Reset();state.Status="Launch verification expired; existing sessions are unaffected.";expired=true;}
                if(expired){progress.Value=CurrentCheck.Progress;phase.Text=CurrentCheck.Stage;status.Text=CurrentCheck.Status;routeSummary.Text=mode.Text+" route • "+(guard.IsFresh()?"Checks completed":"Not verified");RefreshClients();RenderUpdate();}
                if(updates.Expire())RenderUpdate();
                if(previewNotice!=null&&!PreviewFresh()){previewNotice=null;previewSummary="Update status not checked.";RenderUpdate();}
                if(autoUpdates.Checked&&!closing&&active==null&&updateCheck==null&&!updating&&packageChannel==PackageChannel.Standalone&&DateTime.UtcNow>=nextAutomaticCheck)
                { nextAutomaticCheck=DateTime.MaxValue; CheckUpdates(); }
            };
            if (!offline)
            {
                RestorePreferences();
                RestoreRepairConsent();
                autoRepair.CheckedChanged+=delegate{if(!restoringRepair)SaveRepairConsent("codex",autoRepair);};
                autoRepairClaude.CheckedChanged+=delegate{if(!restoringRepair)SaveRepairConsent("claude",autoRepairClaude);};
                RefreshClients();
                Shown+=delegate{RequestInventory();if(!automaticChecked){automaticChecked=true;nextAutomaticCheck=DateTime.UtcNow.AddSeconds(15);}};
                timer.Start();
                NetworkChange.NetworkAddressChanged += NetworkChanged;
                SystemEvents.PowerModeChanged += PowerChanged;
            }
            FormClosing += delegate { closing = true; codexState.Guard.Invalidate();claudeState.Guard.Invalidate(); if (active != null) active.Cancel(); if(updateCheck!=null)updateCheck.Cancel(); foreach(var state in new[]{codexState,claudeState})if(state.SessionWatch!=null)state.SessionWatch.Cancel(); timer.Stop(); };
            Disposed += delegate
            {
                if (!offline) { NetworkChange.NetworkAddressChanged -= NetworkChanged; SystemEvents.PowerModeChanged -= PowerChanged; }
                timer.Dispose();
                if(smallWindowIcon!=null)smallWindowIcon.Dispose();if(largeWindowIcon!=null)largeWindowIcon.Dispose();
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
                foreach(var entry in sourceText){string translated=L(entry.Value);if(entry.Key.Text!=translated)entry.Key.Text=translated;}
                // The fixed navigation rail remains on the left. Page content is RTL.
                pageHost.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;
                foreach(var page in pages.Values)page.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;
                foreach(var nav in navigation.Values){nav.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;nav.TextAlign=rtl?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft;}
                foreach(var control in new Control[]{folder,proxy,log,tool,mode,theme,language})control.RightToLeft=RightToLeft.No;
                chooseCodex.RightToLeft=chooseClaude.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;
                tool.Invalidate();mode.Invalidate();theme.Invalidate();
            }
            finally
            {
                translating=false;
                for(int i=suspended.Count-1;i>=0;i--)suspended[i].ResumeLayout(false);
            }
            // Perform one layout pass rather than recomputing nested grids for each label.
            // Layout visible root once; nested AutoSize containers are laid out by their parents.
            PerformLayout();
            if(pages.ContainsKey(currentPage))pages[currentPage].PerformLayout();
            RenderUpdate();
        }
        private static TableLayoutPanel Card()
        {
            var c=new WorkspaceCard{ColumnCount=2,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,Padding=new Padding(14,12,14,12),Margin=new Padding(0,0,0,12),Tag="card"};
            c.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,122));c.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            return c;
        }
        private static void ConfigureLabel(Label label,string value)
        { label.Text=value;label.AutoSize=true;label.MaximumSize=new Size(620,0);label.Margin=new Padding(3,3,3,5); }
        private static void AddWide(TableLayoutPanel panel,Control control)
        { int row=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(control,0,row);panel.SetColumnSpan(control,2);if(control is TableLayoutPanel||control is FlowLayoutPanel)control.Dock=DockStyle.Top; }
        private static void AddTitle(TableLayoutPanel panel,string value)
        { AddWide(panel,new Label{Text=value,AutoSize=true,Font=new Font("Segoe UI Semibold",12F),Margin=new Padding(3,0,3,4)}); }
        private static FlowLayoutPanel Actions(params Button[] buttons)
        {
            var p=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,WrapContents=true,Margin=new Padding(0,6,0,4)};
            foreach(var b in buttons){b.AutoSize=true;b.Padding=new Padding(9,4,9,4);b.Margin=new Padding(3,3,7,3);p.Controls.Add(b);}
            return p;
        }
        private TableLayoutPanel NewPage(string name,string title,string description)
        {
            var panel=new WorkspacePage{Dock=DockStyle.Fill,Padding=new Padding(24,22,24,12)};
            var grid=new TableLayoutPanel{ColumnCount=2,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            var titleLabel=new Label{Text=title,AutoSize=true,Font=new Font("Segoe UI Semibold",21F),Margin=new Padding(0,0,0,12)};
            var sub=new Label{Tag="muted"};ConfigureLabel(sub,description);sub.Margin=new Padding(0,0,0,12);
            AddWide(grid,titleLabel);if(!String.IsNullOrEmpty(description))AddWide(grid,sub);panel.Attach(grid);pageHost.Controls.Add(panel);panel.Visible=false;pages.Add(name,panel);return grid;
        }
        private void ShowSettingsSection(string section)
        {
            if(!settingsSections.ContainsKey(section))return;
            settingsSection=section;
            var panel=pages["Settings"];panel.SuspendLayout();
            try
            {
                foreach(var group in settingsSections)foreach(Control card in group.Value)card.Visible=group.Key==settingsSection;
                foreach(var tab in settingsTabs){tab.Value.Tag=tab.Key==settingsSection?"nav-active":"nav";ApplyTheme(tab.Value,theme.Text!="Light");}
            }
            finally{panel.ResumeLayout(true);}
        }
        private void ShowPage(string name)
        {
            currentPage=name;
            foreach(var p in pages)p.Value.Visible=p.Key==name;
            pages[name].BringToFront();
            if(name=="Settings")ShowSettingsSection(settingsSection);
            foreach(var item in navigation){item.Value.Tag=item.Key==currentPage?"nav-active":"nav";ApplyTheme(item.Value,theme.Text!="Light");}
            RenderUpdate();
        }
        private void RequestInventory()
        {
            if(offlineMode||closing)return;
            inventoryGeneration++;inventoryKnown=false;inventoryCodex=inventoryClaude=false;
            inventoryDue=DateTime.UtcNow.AddMilliseconds(350);
            RefreshClients();
        }
        private async void RunInventory()
        {
            if(offlineMode||closing||inventoryRunning||active!=null||launchPending)return;
            inventoryDue=DateTime.MaxValue;inventoryRunning=true;
            int generation=inventoryGeneration;string project=folder.Text;
            try
            {
                bool[] result=await Task.Run(delegate
                {
                    string path=CliPathGuard.CurrentSearchPath(Environment.GetEnvironmentVariable("PATH"),project),home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    return new[]{CliPathGuard.ResolveInstalled("codex",project,path,home)!=null,CliPathGuard.ResolveInstalled("claude",project,path,home)!=null};
                });
                if(closing||generation!=inventoryGeneration)return;
                inventoryKnown=true;inventoryCodex=result[0];inventoryClaude=result[1];RefreshClients();
            }
            catch(Exception){if(!closing&&generation==inventoryGeneration){inventoryKnown=false;Write("Local inventory unavailable.");RefreshClients();}}
            finally{inventoryRunning=false;}
        }
        private void RefreshClients()
        {
            try
            {
                bool codex=inventoryCodex,claude=inventoryClaude;
                if(codexState.Route!=null&&codexState.Guard.IsFresh()&&codexState.Exe!=null)codex=true;
                if(claudeState.Route!=null&&claudeState.Guard.IsFresh()&&claudeState.Exe!=null)claude=true;
                codexCard.Text=codex?"Installed • sign-in and service access not verified":inventoryKnown?"Not found • review official setup":"Installation not checked.";
                claudeCard.Text=claude?"Installed • sign-in and service access not verified":inventoryKnown?"Not found • review official setup":"Installation not checked.";
                if(codexState.Route!=null&&codexState.Guard.IsFresh())
                    codexCard.Text="Installed • "+(codexState.Auth?"Local sign-in configured":"Local sign-in not confirmed")+" • "+(codexState.Doctor?"Network checks passed":"Network readiness not confirmed")+" • Model access not tested";
                if(claudeState.Route!=null&&claudeState.Guard.IsFresh())
                    claudeCard.Text="Installed • "+(claudeState.Auth?"Local sign-in configured":"Local sign-in not confirmed")+" • HTTPS checks passed • Model access not tested";
                Control current=tool.Text=="Codex CLI"?codexCard:claudeCard;
                string canonical;
                selectedClient.Text=sourceText.TryGetValue(current,out canonical)?canonical:current.Text;
            }
            catch(Exception){codexCard.Text=claudeCard.Text=selectedClient.Text="Local inventory unavailable.";}
        }
        private static ProcessStartInfo ClaudeInstallCommand(string winget)
        {
            if(String.IsNullOrEmpty(winget)||!Path.IsPathRooted(winget)||!String.Equals(Path.GetFileName(winget),"winget.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(winget))
                throw new InvalidOperationException("Windows App Installer is unavailable.");
            return new ProcessStartInfo(winget,"install --id Anthropic.ClaudeCode --exact --source winget --scope user --silent --disable-interactivity --accept-package-agreements --accept-source-agreements")
                {UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        }
        private async void InstallMissingClaude()
        {
            if(closing||offlineMode||active!=null||updating||launchPending||tool.SelectedIndex!=1||mode.Text!="System"||CurrentCheck.Stage!="Client discovery failed"||CurrentCheck.RepairEligible)return;
            if(MessageBox.Show(this,L("Install official Claude Code using Windows App Installer and accept its package and source agreements? The Windows network route is unchanged. An access denial stops installation."),L("Install Claude Code"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            if(closing||active!=null||updating||launchPending||tool.SelectedIndex!=1||mode.Text!="System")return;
            var own=new CancellationTokenSource();active=own;cancel.Enabled=true;bool installed=false;
            BeginActivity("claude",false,"Installing official Claude Code");
            ShowPage("Connection");
            try
            {
                string alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
                WriteActivity("Running official Windows package manager: Anthropic.ClaudeCode; user scope; one attempt; existing Windows route.");
                ProbeResult result=await Task.Run(delegate{return DiagnosticRunner.Run(ClaudeInstallCommand(alias),300000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                WriteActivity("Windows package manager result: "+(result.TimedOut?"timeout":!result.OutputComplete?"incomplete output":"exit "+result.ExitCode+" (0x"+unchecked((uint)result.ExitCode).ToString("X8")+")"));
                if(result.TimedOut||!result.OutputComplete||result.ExitCode!=0)
                {
                    status.Text="Official installation failed; no alternate source attempted.";
                    Stage(0,"Client discovery failed");return;
                }
                installed=true;
                status.Text="Installation completed; checking installed client.";
                SetActivityStep(status.Text);
            }
            catch(OperationCanceledException){status.Text="Cancelled";}
            catch(Exception ex){if(!closing){status.Text="Official installation failed; no alternate source attempted.";WriteActivity("Installation unavailable: "+ex.GetType().Name);}}
            finally
            {
                EndActivity(status.Text);active=null;own.Dispose();
                if(!closing){cancel.Enabled=false;RequestInventory();RenderUpdate();}
            }
            if(installed&&!closing)BeginScan();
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
        private static bool ValidRouteInput(string route,string address)
        {
            if(route=="Direct"||route=="System")return true;
            if(route!="Manual")return false;
            try{RouteProfile.ParseProxy(address);return true;}catch(ArgumentException){return false;}
        }
        private void RenderRouteInput()
        {
            bool valid=ValidRouteInput(mode.Text,proxy.Text);
            bool manual=mode.Text=="Manual";
            if(proxyLabel!=null){proxyLabel.Visible=manual;proxy.Visible=manual;}
            string guidance=mode.Text=="Manual"?(valid?"Manual HTTP proxy selected.":"Enter a valid HTTP proxy address (host and port), or choose another authorized route."):mode.Text=="Direct"?"Direct: uses the existing OS-managed connection.":"System: follows the configured Windows route.";
            bool idle=active==null&&!updating&&!launchPending;
            scan.Enabled=daily.Enabled=idle&&valid;
            mode.Enabled=folder.Enabled=browse.Enabled=idle;
            proxy.Enabled=idle&&manual;
            string previousGuidance;
            if(!sourceText.TryGetValue(routeHint,out previousGuidance)||previousGuidance!=guidance)routeHint.Text=guidance;
            routeHint.Visible=manual||!valid;
            if(!valid&&active==null&&!updating)status.Text=guidance;
        }
        private void RenderUpdate()
        {
            RenderRouteInput();
            bool standalone=packageChannel==PackageChannel.Standalone;
            updateButton.Visible=standalone&&ReleaseUpdate.TrustConfigured;
            checkUpdate.Visible=standalone;
            previewDownload.Visible=standalone&&!ReleaseUpdate.TrustConfigured;
            storeUpdate.Visible=packageChannel==PackageChannel.Packaged;
            updateButton.Enabled=standalone&&updates.CanInstall(active!=null||updating||updateCheck!=null,ReleaseUpdate.TrustConfigured);
            checkUpdate.Enabled=standalone&&updateCheck==null&&!updating&&ValidRouteInput(mode.Text,proxy.Text);
            launch.Enabled=active==null&&!updating&&!launchPending&&verifiedRoute!=null&&verifiedExe!=null&&guard.IsFresh();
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
            autoRepair.Enabled=autoRepairClaude.Enabled=active==null&&!updating;
            RenderWorkspaceState();
            installPreview.Enabled=standalone&&active==null&&!updating;
        }
        private void RenderWorkspaceState()
        {
            bool idle=active==null&&!updating&&!launchPending;
            chooseCodex.Enabled=chooseClaude.Enabled=idle;
            bool codexSelected=tool.Text=="Codex CLI";
            if(openAiActions!=null)openAiActions.Visible=codexSelected;
            if(anthropicActions!=null)anthropicActions.Visible=!codexSelected;
            desktopHint.Visible=codexSelected&&mode.Text=="Manual";
            status.Visible=!idle&&!desktopChecking;
            readinessSummary.Visible=false;
            missingClientSetup.Visible=idle&&(CurrentCheck.Stage=="Client discovery failed"||CurrentCheck.RepairEligible);
            installClaude.Visible=installClaudeDetails.Visible=idle&&!codexSelected&&CurrentCheck.Stage=="Client discovery failed"&&!CurrentCheck.RepairEligible;
            installClaude.Enabled=installClaudeDetails.Enabled=idle&&!codexSelected&&mode.Text=="System";
            repairNow.Visible=repairDetails.Visible=idle&&CurrentCheck.RepairEligible;repairNow.Enabled=repairDetails.Enabled=idle&&ValidRouteInput(mode.Text,proxy.Text);
            desktopHome.Enabled=desktopDetailsOpen.Enabled=DesktopAvailable();desktopCheck.Enabled=desktopDetailsCheck.Enabled=DesktopAvailable();
            desktopDetailsCheck.Visible=desktopDetailsOpen.Visible=codexSelected;
            desktopRepair.Visible=codexSelected&&idle&&desktopRepairSuggested;desktopRepair.Enabled=idle;
            string scanTitle=codexSelected?"Check Codex CLI":"Check Claude Code",openTitle=codexSelected?"Open Codex CLI":"Open Claude Code";
            string oldTitle;if(!sourceText.TryGetValue(scan,out oldTitle)||oldTitle!=scanTitle)scan.Text=scanTitle;
            if(!sourceText.TryGetValue(launch,out oldTitle)||oldTitle!=openTitle)launch.Text=openTitle;
            claudeCheck.Enabled=idle&&ValidRouteInput(mode.Text,proxy.Text);
            codexOpen.Enabled=idle&&codexState.Exe!=null&&codexState.Guard.IsFresh();claudeOpen.Enabled=idle&&claudeState.Exe!=null&&claudeState.Guard.IsFresh();
            string hint=mode.Text=="Manual"?"Desktop does not inherit the manual CLI proxy.":desktopTone=="error"?"Desktop verification expired or unavailable.":desktopRegistration!=null?"Supported Desktop registration found; activation does not verify connectivity.":"Desktop uses its own network settings. CLI checks are separate.";
            string hintPrior;if(!sourceText.TryGetValue(desktopHint,out hintPrior)||hintPrior!=hint)desktopHint.Text=hint;
            daily.Tag="secondary";
            chooseCodex.SelectedClient=tool.SelectedIndex==0;chooseClaude.SelectedClient=tool.SelectedIndex==1;
            chooseCodex.AccessibleDescription=L(chooseCodex.SelectedClient?"Selected tool":"Select this tool");chooseClaude.AccessibleDescription=L(chooseClaude.SelectedClient?"Selected tool":"Select this tool");
            chooseCodex.Invalidate();chooseClaude.Invalidate();
            cancel.Visible=cancelDetails.Visible=!idle;cancelDetails.Enabled=cancel.Enabled;
            progress.Visible=!idle&&progress.Value>0;
            bool valid=ValidRouteInput(mode.Text,proxy.Text);

            // Claude HTTPS/auth alone does not establish a live provider session.
            string cliTone=ToneFor(CurrentCheck,codexSelected,!idle&&!desktopChecking,valid);
            connectionTone=codexSelected?CombinedTone(cliTone,desktopChecking?"busy":desktopTone):cliTone;
            SetStatusButton((WorkspaceButton)daily,ToneFor(codexState,true,!idle&&!desktopChecking&&codexSelected,valid));
            SetStatusButton(claudeCheck,ToneFor(claudeState,false,!idle&&!desktopChecking&&!codexSelected,valid));
            SetStatusButton(desktopCheck,desktopChecking?"busy":desktopTone);
            SetStatusButton(desktopDetailsCheck,desktopChecking?"busy":desktopTone);
            SetStatusButton((WorkspaceButton)scan,cliTone);
            SetToolState(desktopStateText,desktopChecking?"busy":desktopTone,desktopRegistration!=null||desktopTone=="error"?desktopEvidence:null);
            SetToolState(codexStateText,((WorkspaceButton)daily).StatusTone,((WorkspaceButton)daily).StatusTone=="error"?codexState.Status:codexState.Route!=null&&codexState.Guard.IsFresh()?codexState.Auth?(codexState.Doctor?"HTTP and WebSocket verified; model not tested.":"WebSocket or HTTP not confirmed."):"Local sign-in not confirmed":null);
            SetToolState(claudeStateText,claudeCheck.StatusTone,claudeCheck.StatusTone=="error"?claudeState.Status:claudeState.Route!=null&&claudeState.Guard.IsFresh()?claudeState.Auth?"HTTPS and local sign-in verified; model not tested.":"Local sign-in not confirmed":null);
            var connectionButton=(WorkspaceButton)navigation["Connection"];
            connectionButton.StatusTone=connectionTone;
            connectionButton.AccessibleDescription=L(connectionTone=="success"?"Readiness checks passed":connectionTone=="busy"?"Checking environment":(connectionTone=="warning"||connectionTone=="error")?"Review check results":"Ready to check");
            ApplyTheme(connectionButton,theme.Text!="Light");
            string summary=connectionTone=="busy"?"Checking environment":!valid?"Network settings need attention":connectionTone=="success"?"Readiness checks passed":connectionTone=="warning"||connectionTone=="error"?"Review check results":"Ready to check";
            string prior;if(!sourceText.TryGetValue(readinessSummary,out prior)||prior!=summary)readinessSummary.Text=summary;
            readinessSummary.Tag=connectionTone=="success"?"success-text":connectionTone=="error"?"error-text":connectionTone=="warning"?"warning-text":"muted";ApplyTheme(readinessSummary,theme.Text!="Light");
            reportIssue.Tag=connectionTone=="warning"||connectionTone=="error"||desktopTone=="error"?"attention":"secondary";ApplyTheme(reportIssue,theme.Text!="Light");
            string session;if(sourceText.TryGetValue(sessionStatus,out session))
            {homeSession.Visible=session!="No session started by this launcher.";string old;if(!sourceText.TryGetValue(homeSession,out old)||old!=session)homeSession.Text=session;}
        }
        private static string CombinedTone(string cli,string desktop)
        {
            foreach(string tone in new[]{"busy","error","warning","success"})
                if(cli==tone||desktop==tone)return tone;
            return "neutral";
        }
        private static string ToneFor(ClientCheck state,bool codex,bool busy,bool valid)
        {
            if(busy)return "busy";
            if(!valid)return "warning";
            if(state.Stage=="Check failed"||state.Stage=="Endpoint check stopped"||state.Stage=="Client discovery failed")return "error";
            if(state.Guard.IsFresh()&&state.Route!=null)
                return codex&&state.Auth&&state.Doctor&&!state.WebsiteWarning?"success":"warning";
            return state.Stage=="Cancelled"?"warning":"neutral";
        }
        private void SetStatusButton(WorkspaceButton button,string tone)
        {
            button.StatusTone=tone;button.AccessibleDescription=L(tone=="success"?"Readiness checks passed":tone=="busy"?"Checking environment":tone=="warning"||tone=="error"?"Review check results":"Ready to check");
            ApplyTheme(button,theme.Text!="Light");
        }
        private static string ConnectionTone(bool idle,bool valid,bool verified,bool fault)
        {return !idle?"busy":!valid||fault?"warning":verified?"success":"neutral";}
        private void ResetUpdate()
        {
            updateGeneration++;if(updateCheck!=null)updateCheck.Cancel();updates.Reset();previewNotice=null;previewSummary="";updateFailure="";previewCheckedUtc=DateTime.MinValue;
            nextAutomaticCheck=autoUpdates.Checked&&automaticChecked?DateTime.UtcNow.AddMinutes(2):DateTime.MaxValue;RenderUpdate();
        }
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
        [DllImport("user32.dll",CharSet=CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBar();
            RestoreWindowIcons();
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);RestoreWindowIcons();
        }
        private void RestoreWindowIcons()
        {
            if(!IsHandleCreated||IsDisposed)return;
            if(smallWindowIcon!=null)SendMessage(Handle,0x0080,IntPtr.Zero,smallWindowIcon.Handle);
            if(largeWindowIcon!=null)SendMessage(Handle,0x0080,new IntPtr(1),largeWindowIcon.Handle);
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
        private static DateTime NextUpdateCheck(DateTime now,bool enabled,bool available,bool failed)
        {return !enabled?DateTime.MaxValue:failed?now.AddMinutes(15):available?now.AddMinutes(25):now.AddHours(12);}
        private async void CheckUpdates()
        {
            if(closing||updateCheck!=null||updating||packageChannel!=PackageChannel.Standalone)return;
            if(!ValidRouteInput(mode.Text,proxy.Text)){nextAutomaticCheck=DateTime.MaxValue;updateFailure="Configure the selected route before checking updates.";RenderUpdate();return;}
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
            catch(Exception ex){if(generation==updateGeneration){updates.Failure();previewNotice=null;previewCheckedUtc=DateTime.UtcNow;previewSummary="Update check unavailable. Use Check now to try again.";nextAutomaticCheck=NextUpdateCheck(DateTime.UtcNow,autoUpdates.Checked,false,true);updateFailure=ex is InvalidOperationException||ex is ArgumentException||ex is FormatException?ex.Message:"Update diagnostic: "+ex.GetType().Name;}}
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
            CurrentCheck.Progress=value;progress.Value = value;progress.Invalidate();
            checkStage=description;phase.Text = description;
            if(activityRunning&&activityIsCli){activityProgress.Value=value;activityProgress.Invalidate();SetActivityStep(description);}
            RenderWorkspaceState();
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
        private static string RepairConsentPath(string client="codex"){return Path.Combine(Path.GetDirectoryName(LauncherPreferences.DefaultPath()),client=="codex"?"repair-consent.v2":"claude-repair-consent.v1");}
        private void RestoreRepairConsent()
        {
            restoringRepair=true;
            try{var p=LauncherPreferences.Load(RepairConsentPath());autoRepair.Checked=p!=null&&p.Tool=="Codex CLI"&&p.AutoUpdates;}
            catch(Exception){autoRepair.Checked=false;Write("Codex repair consent unavailable; automatic repair disabled.");}
            try{var p=LauncherPreferences.Load(RepairConsentPath("claude"));autoRepairClaude.Checked=p!=null&&p.Tool=="Claude Code"&&p.AutoUpdates;}
            catch(Exception){autoRepairClaude.Checked=false;Write("Claude repair consent unavailable; automatic repair disabled.");}
            finally{restoringRepair=false;}
        }
        private void SaveRepairConsent(string client,CheckBox consent)
        {
            try{if(consent.Checked)new LauncherPreferences(client=="codex"?"Codex CLI":"Claude Code","Direct","","","Dark","en",true).Save(RepairConsentPath(client));else LauncherPreferences.Forget(RepairConsentPath(client));}
            catch(Exception){restoringRepair=true;consent.Checked=false;restoringRepair=false;Write("Repair consent could not be saved; automatic repair disabled for this session.");}
        }
        private void ForgetPreferences()
        {
            try { LauncherPreferences.Forget(LauncherPreferences.DefaultPath()); LauncherPreferences.Forget(AppearancePreferences.DefaultPath()); LauncherPreferences.Forget(RepairConsentPath());LauncherPreferences.Forget(RepairConsentPath("claude"));autoRepair.Checked=false;autoRepairClaude.Checked=false; Write("Saved preferences deleted; current form remains unchanged."); MessageBox.Show(this,L("Preferences deleted."),L("Settings")); }
            catch (Exception) { MessageBox.Show(this,L("Could not delete preferences."),L("Settings")); }
        }
        private static WorkspaceCard ToolGroup(int rows)
        {
            var grid=new WorkspaceCard{ColumnCount=3,RowCount=rows,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,Padding=new Padding(12,8,12,8),Margin=new Padding(0,0,0,8),Tag="card"};
            foreach(int width in new[]{30,35,35})grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,width));
            return grid;
        }
        private static void AddToolState(TableLayoutPanel grid,int row,Label label)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ConfigureLabel(label,"Not checked");label.Tag="muted";grid.Controls.Add(label,0,row);grid.SetColumnSpan(label,3);
        }
        private void SetToolState(Label label,string tone,string evidence)
        {
            string value=tone=="busy"?"Checking environment":tone=="error"?(evidence??"Check failed — see diagnostics"):evidence??(tone=="warning"?"Review check results":tone=="success"?"Readiness checks passed":"Not checked");
            string old;if(!sourceText.TryGetValue(label,out old)||old!=value)label.Text=value;
            label.Tag=tone=="success"?"success-text":tone=="error"?"error-text":tone=="warning"?"warning-text":"muted";
            ApplyTheme(label,theme.Text!="Light");
        }
        private static void AddToolRow(TableLayoutPanel grid,int row,string name,Button check,Button open)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var caption=new Label{Text=name,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(4,4,4,4)};
            grid.Controls.Add(caption,0,row);
            foreach(var button in new[]{check,open})
            {
                button.AutoSize=false;button.Height=38;button.MinimumSize=new Size(0,38);button.Dock=DockStyle.Fill;
                button.Padding=new Padding(4,2,4,2);button.Margin=new Padding(3,3,3,3);
            }
            grid.Controls.Add(check,1,row);grid.Controls.Add(open,2,row);
        }
        private static Label AddRow(TableLayoutPanel grid, int row, string label, Control control)
        {
            if(grid.RowCount<=row){grid.RowCount=row+1;grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));}
            var caption=new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left };
            grid.Controls.Add(caption,0,row);
            control.Dock = DockStyle.Fill; control.Margin = new Padding(3,3,3,3); grid.Controls.Add(control, 1, row);return caption;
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
            if(control is WorkspaceProgress){control.BackColor=SystemInformation.HighContrast?SystemColors.ControlDark:dark?Color.FromArgb(62,67,74):Color.FromArgb(205,199,189);control.ForeColor=dark?Color.FromArgb(44,151,157):Color.FromArgb(17,109,117);control.Invalidate();}
            if(control is FlowLayoutPanel&&control.Parent!=null&&Object.Equals(control.Parent.Tag,"card"))control.BackColor=surface;
            if(control is Label)
            {
                control.BackColor=Color.Transparent;
                if(Object.Equals(control.Tag,"muted")&&!SystemInformation.HighContrast)
                    control.ForeColor=dark?Color.FromArgb(159,170,181):Color.FromArgb(89,99,105);
                if(Object.Equals(control.Tag,"success-text")&&!SystemInformation.HighContrast)control.ForeColor=dark?Color.FromArgb(137,207,166):Color.FromArgb(31,113,67);
                if(Object.Equals(control.Tag,"warning-text")&&!SystemInformation.HighContrast)control.ForeColor=dark?Color.FromArgb(242,192,115):Color.FromArgb(133,79,16);
                if(Object.Equals(control.Tag,"error-text")&&!SystemInformation.HighContrast)control.ForeColor=dark?Color.FromArgb(255,154,151):Color.FromArgb(160,39,39);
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
                    {button.BackColor=dark?Color.FromArgb(17,110,116):Color.FromArgb(17,109,117);button.ForeColor=Color.White;button.FlatAppearance.BorderColor=button.BackColor;}
                    if(Object.Equals(button.Tag,"nav")||Object.Equals(button.Tag,"nav-active"))
                    {button.FlatAppearance.BorderSize=0;button.BackColor=Object.Equals(button.Tag,"nav-active")?(dark?Color.FromArgb(48,65,69):Color.FromArgb(207,226,222)):surface;}
                }
            }
            if(control is WorkspaceButton)
            {
                var wb=(WorkspaceButton)control;wb.Dark=dark;
                if(!SystemInformation.HighContrast&&wb.StatusTone=="success")wb.ForeColor=dark?Color.FromArgb(137,207,166):Color.FromArgb(31,113,67);
                else if(!SystemInformation.HighContrast&&wb.StatusTone=="warning")wb.ForeColor=dark?Color.FromArgb(242,192,115):Color.FromArgb(133,79,16);
                else if(!SystemInformation.HighContrast&&wb.StatusTone=="error")wb.ForeColor=dark?Color.FromArgb(255,154,151):Color.FromArgb(160,39,39);
                else if(!SystemInformation.HighContrast&&wb.StatusTone=="neutral")wb.ForeColor=dark?Color.FromArgb(159,170,181):Color.FromArgb(89,99,105);
                if(!SystemInformation.HighContrast&&Object.Equals(wb.Tag,"attention")){wb.ForeColor=dark?Color.FromArgb(242,192,115):Color.FromArgb(133,79,16);wb.FlatAppearance.BorderColor=wb.ForeColor;}
            }
            if(control is WorkspaceButton&&((WorkspaceButton)control).StatusTone!=""&&!SystemInformation.HighContrast&&!Object.Equals(control.Tag,"nav")&&!Object.Equals(control.Tag,"nav-active"))
            {
                var wb=(WorkspaceButton)control;wb.FlatAppearance.BorderColor=wb.ForeColor;
                if(wb.StatusTone=="success")wb.BackColor=dark?Color.FromArgb(29,66,47):Color.FromArgb(217,239,222);
                if(wb.StatusTone=="warning")wb.BackColor=dark?Color.FromArgb(66,53,32):Color.FromArgb(250,237,204);
                if(wb.StatusTone=="error")wb.BackColor=dark?Color.FromArgb(70,36,39):Color.FromArgb(250,222,221);
            }
            if(control is WorkspaceCard)((WorkspaceCard)control).Dark=dark;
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
            codexState.Guard.Invalidate();claudeState.Guard.Invalidate();
            if(closing||!IsHandleCreated||Interlocked.Exchange(ref networkNotificationPending,1)!=0)return;
            try{BeginInvoke(new Action(delegate
            {
                Interlocked.Exchange(ref networkNotificationPending,0);
                if(closing||IsDisposed)return;
                Invalidate("Network or power state changed. Recheck.");
                Write("Windows reported a network or power change. Existing sessions were not stopped.");ResetUpdate();
            }));}
            catch(InvalidOperationException){Interlocked.Exchange(ref networkNotificationPending,0);}
        }
        private void BeginActivity(string client,bool cli,string step)
        {
            activityClient=client;activityRunning=true;activityIsCli=cli;
            activityOwner.Text=client=="codex"?"Codex CLI":client=="claude"?"Claude Code":"Codex Desktop";
            activityClock.Restart();activityLastHeartbeat=0;activityProgress.Value=0;activityProgress.Visible=cli;
            SetActivityStep(step);RenderActivityClock();
        }
        private void SetActivityStep(string step)
        {
            if(!activityRunning||closing)return;
            activityStep.Text=step;
            activityLastHeartbeat=activityClock.ElapsedMilliseconds;
            WriteActivity(step);
        }
        private void RenderActivityClock()
        {
            var elapsed=activityClock.Elapsed;
            string value=((int)elapsed.TotalMinutes).ToString("00")+":"+elapsed.Seconds.ToString("00");
            if(activityElapsed.Text!=value)activityElapsed.Text=value;
            if(activityRunning&&activityClock.ElapsedMilliseconds-activityLastHeartbeat>=10000)
            {
                activityLastHeartbeat=activityClock.ElapsedMilliseconds;
                WriteActivity("Operation still running; elapsed "+value+". No completion assumed.");
            }
        }
        private void EndActivity(string result)
        {
            if(!activityRunning)return;
            activityClock.Stop();activityRunning=false;
            if(closing)return;
            activityStep.Text=result;RenderActivityClock();
            WriteActivity(result);WriteActivity("Elapsed: "+activityElapsed.Text);
        }
        private void WriteActivity(string line)
        {
            if(String.IsNullOrEmpty(line))return;
            Write(activityClient!=null&&!line.StartsWith("[",StringComparison.Ordinal)?"["+activityClient+"] "+line:line);
        }
        private void Write(string line)
        {
            // Bounded in-memory diagnostic history; retain recent interruption evidence.
            if(closing||IsDisposed)return;
            if(line==null)return;
            if(line.Length>2048)line=line.Substring(0,2048);
            if(log.TextLength>48000)
            {
                string old=log.Text;
                int cut=old.IndexOf('\n',old.Length-24000);
                log.Select(0,cut>=0?cut+1:old.Length-24000);
                log.SelectedText="";
            }
            log.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+line+Environment.NewLine);
            log.SelectionStart=log.TextLength;log.ScrollToCaret();
        }
        private void CancelCurrentCheck()
        {
            if(active==null)return;
            active.Cancel();
            if(!desktopChecking&&!updating){CurrentCheck.Reset();status.Text="Check cancelled or invalidated. Verify again.";Stage(0,"Cancelled");}
            Write("Cancellation requested. Other tool results and existing sessions retained.");
            RenderUpdate();
        }
        private void Invalidate(string reason,bool cancelOperation=true)
        {
            if(reason=="Route changed."||reason=="Proxy changed."||reason=="Network or power state changed. Recheck."){desktopRegistration=null;desktopTone="neutral";desktopRepairSuggested=false;desktopEvidence="Desktop found; connection not verified.";}
            codexState.Reset();claudeState.Reset(); launch.Enabled = false;desktop.Enabled=DesktopAvailable();
            if (cancelOperation&&active != null) active.Cancel();
            status.Text = reason;
            routeSummary.Text=mode.Text+" route • Not verified";
            Stage(0, "Connection not verified");
            RefreshClients();RenderWorkspaceState();
        }
        // A public website HEAD transport failure is distinct from provider readiness.
        // Only this narrow direct-route TCP case permits collecting independent official diagnostics.
        // No alternate route, policy-denial retry or TLS exception is permitted.
        private static bool IsAdvisoryWebsiteFailure(string tool,string route,Uri endpoint,HttpsProbe result)
        {
            return tool=="codex"&&endpoint.AbsoluteUri=="https://chatgpt.com/"&&result!=null&&result.Status==0&&
                ((route=="Direct"&&result.ConnectStatus==0&&result.ExitCode==7)||
                 ((route=="Direct"||route=="System"||route=="Manual")&&result.ExitCode==28&&(result.ConnectStatus==0||result.ConnectStatus==200)));
        }
        // Only the existing official npm package, exact stable version, standard user prefix.
        // Isolated recovery copy, no lifecycle scripts, no shell, no elevation or global PATH changes.
        private static string OfficialNpmPackage(string client)
        {if(client=="codex")return "@openai/codex";if(client=="claude")return "@anthropic-ai/claude-code";throw new ArgumentException("Unsupported recovery client.");}
        private static string RepairVersion(string json,string client="codex")
        {
            try
            {
                if(String.IsNullOrEmpty(json)||json.Length>16384)return null;
                var p=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=16384,RecursionLimit=8}.DeserializeObject(json) as Dictionary<string,object>;
                object name,version,bin,entry;
                if(p==null||!p.TryGetValue("name",out name)||!Object.Equals(name,OfficialNpmPackage(client))||!p.TryGetValue("version",out version)||!(version is string)||!p.TryGetValue("bin",out bin))return null;
                var map=bin as Dictionary<string,object>;
                if(map==null||!map.TryGetValue(client,out entry)||!(entry is string))return null;
                string binPath=(string)entry;
                if(client=="codex"&&binPath!="bin/codex.js")return null;
                if(client=="claude"&&(binPath.Length>128||!System.Text.RegularExpressions.Regex.IsMatch(binPath,@"\A(?:\./)?(?:[A-Za-z0-9_-]+/)*[A-Za-z0-9_-]+\.(?:js|cjs|mjs|exe)\z")))return null;
                return System.Text.RegularExpressions.Regex.IsMatch((string)version,@"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z")?(string)version:null;
            }
            catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
        }
        private static ProcessStartInfo CreateStagedRepair(string prefix,string nodeRoot,string version,bool online,string client)
        {
            if(String.IsNullOrEmpty(version)||!System.Text.RegularExpressions.Regex.IsMatch(version,@"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))throw new ArgumentException("Invalid repair version.");
            if(!Path.IsPathRooted(prefix)||prefix.IndexOfAny(new[]{'"','\r','\n'})>=0)throw new ArgumentException("Invalid repair prefix.");
            string node=Path.Combine(nodeRoot,"node.exe"),npm=Path.Combine(nodeRoot,@"node_modules\npm\bin\npm-cli.js");
            if(!File.Exists(node)||!File.Exists(npm))throw new InvalidOperationException("Standard Node.js / npm installation not found; automatic repair unavailable.");
            string userConfig=Path.Combine(prefix,"repair-user.npmrc"),globalConfig=Path.Combine(prefix,"repair-global.npmrc");
            string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"npm-cache");
            if(cache.IndexOfAny(new[]{'"','\r','\n'})>=0)throw new ArgumentException("Invalid npm cache location.");
            var psi=new ProcessStartInfo(node,"\""+npm+"\" install --global "+OfficialNpmPackage(client)+"@"+version+" --prefix \""+prefix+"\" --cache \""+cache+"\" --userconfig \""+userConfig+"\" --globalconfig \""+globalConfig+"\" --registry=https://registry.npmjs.org/ --strict-ssl=true "+(online?"--prefer-offline":"--offline")+" --include=optional --bin-links=true --ignore-scripts --no-audit --no-fund --fetch-retries=0 --loglevel=error"){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
            var remove=new List<string>();
            foreach(string key in psi.EnvironmentVariables.Keys)
                if(key.StartsWith("npm_config_",StringComparison.OrdinalIgnoreCase)||key.Equals("NODE_OPTIONS",StringComparison.OrdinalIgnoreCase)||key.Equals("NODE_PATH",StringComparison.OrdinalIgnoreCase)||key.Equals("NODE_EXTRA_CA_CERTS",StringComparison.OrdinalIgnoreCase)||key.Equals("NODE_TLS_REJECT_UNAUTHORIZED",StringComparison.OrdinalIgnoreCase))remove.Add(key);
            foreach(string key in remove)psi.EnvironmentVariables.Remove(key);
            new RouteProfile(null).Apply(psi);
            psi.EnvironmentVariables["NoDefaultCurrentDirectoryInExePath"]="1";
            return psi;
        }
        private void RequestRepair()
        {
            if(active!=null||updating||launchPending||!CurrentCheck.RepairEligible)return;
            var consent=tool.SelectedIndex==1?autoRepairClaude:autoRepair;
            if(!consent.Checked)
            {
                if(MessageBox.Show(this,L("Allow isolated repair of the existing official npm package? Account and original installation are preserved."),L("Repair and recheck"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
                consent.Checked=true;
                if(!consent.Checked)return;
            }
            BeginScan();
        }
        private static bool MissingCodexDependency(ProbeResult result)
        {return result!=null&&!result.TimedOut&&result.ExitCode!=0&&result.OutputComplete&&(result.Output??"").IndexOf("Missing optional dependency @openai/codex-",StringComparison.Ordinal)>=0;}
        private static string ReadRepairVersion(string package,string client)
        {
            RecoveryStorage.RejectRedirectedPath(package);
            if(!File.Exists(package))return null;
            using(var stream=new FileStream(package,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>16384)return null;
                byte[] data=new byte[16385];int total=0,n;
                while(total<data.Length&&(n=stream.Read(data,total,data.Length-total))>0)total+=n;
                if(total>16384)return null;
                return RepairVersion(System.Text.Encoding.UTF8.GetString(data,0,total).TrimStart('\uFEFF'),client);
            }
        }
        private static async Task<bool> CheckRecoveredCli(string executable,string searchPath,string version,CancellationToken token,string client)
        {
            if(executable==null)return false;
            RecoveryStorage.RejectRedirectedPath(executable);
            var psi=CliPathGuard.Create(executable,"--version",false,Environment.SystemDirectory,searchPath);
            new RouteProfile(null).Apply(psi);
            var result=await Task.Run(delegate{return DiagnosticRunner.Run(psi,15000,token);},token).ConfigureAwait(false);
            return !result.TimedOut&&result.ExitCode==0&&result.OutputComplete&&
                (client=="codex"?(result.StandardOutput??result.Output??"").Trim().Equals("codex-cli "+version,StringComparison.Ordinal):(result.StandardOutput??result.Output??"").Trim().Equals(version+" (Claude Code)",StringComparison.Ordinal));
        }
        private async Task<string> RepairNpmClient(string client,string expectedExe,string project,string searchPath,bool online,CancellationToken token)
        {
            SetActivityStep("Checking repair eligibility");
            string prefix=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm");
            string shim=Path.Combine(prefix,client+".cmd");
            if(expectedExe!=null&&!String.Equals(shim,expectedExe,StringComparison.OrdinalIgnoreCase)){WriteActivity("["+client+"] Repair unavailable: installation is not the supported user npm shim.");return null;}
            string packageRelative=Path.Combine("node_modules",OfficialNpmPackage(client).Replace('/','\\'),"package.json");
            string package=Path.Combine(prefix,packageRelative);
            string version=ReadRepairVersion(package,client);if(version==null){WriteActivity("["+client+"] Repair unavailable: no valid existing official npm package metadata. No new installation attempted.");return null;}
            string root=Path.Combine(Path.GetDirectoryName(LauncherPreferences.DefaultPath()),"recovery",client);
            using(var lease=RecoveryStorage.TryAcquire(root))
            {
            if(lease==null){WriteActivity("Recovery storage is busy or unavailable. No concurrent repair attempted.");return null;}
            token.ThrowIfCancellationRequested();
            string recovered=Path.Combine(root,version);
            RecoveryStorage.RejectRedirectedPath(recovered);
            if(Directory.Exists(recovered))
            {
                string candidate=CliPathGuard.Resolve(client,recovered,project);
                if(ReadRepairVersion(Path.Combine(recovered,packageRelative),client)==version&&await CheckRecoveredCli(candidate,searchPath,version,token,client))
                {WriteActivity("Previously recovered client verified; original installation retained.");return candidate;}
                WriteActivity("Existing recovery copy failed validation; original recovery directory retained.");
                recovered=Path.Combine(root,version+"-alternate");
                RecoveryStorage.RejectRedirectedPath(recovered);
                if(Directory.Exists(recovered))
                {
                    candidate=CliPathGuard.Resolve(client,recovered,project);
                    if(ReadRepairVersion(Path.Combine(recovered,packageRelative),client)==version&&await CheckRecoveredCli(candidate,searchPath,version,token,client))
                    {WriteActivity("Alternate recovered client verified; original installation retained.");return candidate;}
                    WriteActivity("Both recovery copies failed validation. No overwrite or unlimited retries.");return null;
                }
            }
            string stage=Path.Combine(root,"stage-"+Guid.NewGuid().ToString("N"));
            string nodeRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs");
            var psi=CreateStagedRepair(stage,nodeRoot,version,online,client);
            Directory.CreateDirectory(stage);
            try
            {
                File.WriteAllText(Path.Combine(stage,"repair-user.npmrc"),"");
                File.WriteAllText(Path.Combine(stage,"repair-global.npmrc"),"");
                WriteActivity("Staging one recovery of "+client+" "+version+(online?" using official npm (cache preferred).":" from local npm cache only."));
                status.Text="Recovering the selected client in a separate folder...";
                SetActivityStep("Recovering the selected client in a separate folder...");
                var result=await Task.Run(delegate{return DiagnosticRunner.Run(psi,300000,token);},token);
                token.ThrowIfCancellationRequested();
                if(result.TimedOut||result.ExitCode!=0||!result.OutputComplete){WriteActivity("["+client+"] Recovery failed: "+(result.TimedOut?"timeout":!result.OutputComplete?"incomplete output":"npm exit "+result.ExitCode)+". Original installation unchanged; no retry.");return null;}
                SetActivityStep("Validating recovered client");
                string candidate=CliPathGuard.Resolve(client,stage,project);
                if(ReadRepairVersion(Path.Combine(stage,packageRelative),client)!=version||!await CheckRecoveredCli(candidate,searchPath,version,token,client))
                {WriteActivity("Staged recovery failed version validation. Original installation unchanged.");return null;}
                token.ThrowIfCancellationRequested();
                Directory.Move(stage,recovered);
                candidate=CliPathGuard.Resolve(client,recovered,project);
                if(!await CheckRecoveredCli(candidate,searchPath,version,token,client))return null;
                WriteActivity("Recovered client verified. Original installation and account files retained.");return candidate;
            }
            finally
            {
                // Only the unique folder created for this operation; never the original install.
                try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            }
        }
        private async void BeginScan(bool offerMissingInstall=false)
        {
            if (active != null || updating || launchPending) return;
            if(!ValidRouteInput(mode.Text,proxy.Text)){RenderRouteInput();return;}
            CurrentCheck.Reset();status.Text="Checking configured route...";Stage(0,"Connection not verified");
            string selectedTool = tool.Text == "Codex CLI" ? "codex" : "claude";
            BeginActivity(selectedTool,true,"Starting a new readiness check.");
            string selectedMode = mode.Text, manual = proxy.Text, project = folder.Text;
            bool allowRepair=selectedTool=="codex"?autoRepair.Checked:autoRepairClaude.Checked,repairAttempted=false,offerInstall=false;
            var own = new CancellationTokenSource();
            active = own; scan.Enabled = daily.Enabled = readinessButton.Enabled = false; cancel.Enabled = true; RenderUpdate();
            long generation = guard.Begin();
            Stage(1, "1 / 6   Locate installed tool");
            try
            {
                var endpoints = selectedTool == "codex" ? new[] { new Uri("https://chatgpt.com/"), new Uri("https://auth.openai.com/") } : new[] { new Uri("https://api.anthropic.com/"), new Uri("https://claude.ai/") };
                var location=await Task.Run(delegate
                {
                    own.Token.ThrowIfCancellationRequested();
                    if(!Directory.Exists(project))throw new InvalidOperationException("Choose an existing project directory.");
                    string dir=Path.GetFullPath(project);
                    string path=CliPathGuard.CurrentSearchPath(Environment.GetEnvironmentVariable("PATH"),dir);
                    string executable=CliPathGuard.ResolveInstalled(selectedTool,dir,path,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                    return new[]{dir,path,executable};
                },own.Token);
                own.Token.ThrowIfCancellationRequested();
                string full=location[0],searchPath=location[1],exe=location[2];
                if(exe==null&&allowRepair)
                {
                    repairAttempted=true;
                    exe=await RepairNpmClient(selectedTool,null,full,searchPath,selectedMode=="Direct",own.Token);
                    own.Token.ThrowIfCancellationRequested();
                }
                if (exe == null)
                {
                    string packagePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm","node_modules",OfficialNpmPackage(selectedTool).Replace('/','\\'),"package.json");
                    bool npmPackagePresent=File.Exists(packagePath);
                    CurrentCheck.RepairEligible=await Task.Run(delegate{return ReadRepairVersion(packagePath,selectedTool)!=null;},own.Token);
                    status.Text = npmPackagePresent?"Official npm package found but CLI launcher missing or not discoverable. No network check was performed.":"Client installation not found; no network check was performed.";
                    Stage(0, "Client discovery failed");
                    offerInstall=offerMissingInstall&&selectedTool=="claude"&&!CurrentCheck.RepairEligible&&selectedMode=="System";
                    WriteActivity("["+selectedTool+"] "+(npmPackagePresent?"Possible incomplete npm installation. "+(allowRepair?"Recovery did not succeed.":"Enable repair consent in Settings and recheck."):"CLI not installed or not discovered in supported local locations. Use Clients > Official setup. No installation attempted."));
                    return;
                }
                WriteActivity("["+selectedTool+"] Installed CLI path selected (publisher not verified).");
                RouteProfile profile = await Task.Run(delegate { return RouteProfile.Select(selectedMode, manual, endpoints); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                Stage(2, "2 / 6   Verify client startup");
                // Probe outside the project. Never send a model prompt or log raw client output.
                ProcessStartInfo psi = CliPathGuard.Create(exe, "--version", false, Environment.SystemDirectory,searchPath);
                profile.Apply(psi);
                ProbeResult version = await Task.Run(delegate { return DiagnosticRunner.Run(psi, 10000, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(allowRepair&&!repairAttempted&&((selectedTool=="codex"&&MissingCodexDependency(version))||(selectedTool=="claude"&&version.OutputComplete&&!version.TimedOut&&version.ExitCode!=0&&(version.Output??"").IndexOf("Missing optional dependency @anthropic-ai/claude-code-",StringComparison.Ordinal)>=0)))
                {
                    repairAttempted=true;
                    string recoveredExe=await RepairNpmClient(selectedTool,exe,full,searchPath,selectedMode=="Direct",own.Token);
                    if(recoveredExe!=null)
                    {
                        SetActivityStep("2 / 6   Verify client startup");
                        exe=recoveredExe;
                        psi=CliPathGuard.Create(exe,"--version",false,Environment.SystemDirectory,searchPath);profile.Apply(psi);
                        version=await Task.Run(delegate{return DiagnosticRunner.Run(psi,10000,own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                    }
                }
                if(version.TimedOut||version.ExitCode!=0||!version.OutputComplete)
                {
                    string detail=version.TimedOut?"CLI version check timed out.":!version.OutputComplete?"CLI version output incomplete.":"CLI version check failed; exit code "+version.ExitCode+".";
                    if(version.OutputComplete&&((selectedTool=="codex"&&MissingCodexDependency(version))||(selectedTool=="claude"&&(version.Output??"").IndexOf("Missing optional dependency @anthropic-ai/claude-code-",StringComparison.Ordinal)>=0)))
                    {
                        string prefix=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm");
                        string packagePath=Path.Combine(prefix,"node_modules",OfficialNpmPackage(selectedTool).Replace('/','\\'),"package.json");
                        CurrentCheck.RepairEligible=String.Equals(exe,Path.Combine(prefix,selectedTool+".cmd"),StringComparison.OrdinalIgnoreCase)&&await Task.Run(delegate{return ReadRepairVersion(packagePath,selectedTool)!=null;},own.Token);
                        detail="Official npm installation incomplete: platform dependency missing. Review repair consent or official setup.";
                    }
                    throw new InvalidOperationException(detail);
                }
                WriteActivity("["+selectedTool+"] CLI version command completed.");
                // Installation and local authentication are separate evidence from network reachability.
                WriteActivity("["+selectedTool+"] Local executable startup verified; no model request sent.");
                Stage(3, "3 / 6   Check local authentication");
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
                    WriteActivity(authOk ? "Claude reports local authentication configured; subscription, access eligibility and model readiness are not verified." :
                        state==ClaudeAuthState.SignedOut ? "Claude reports not signed in; consult the official login instructions if eligible." :
                        "Claude authentication status unavailable or unrecognized; no automatic launch.");
                }
                else WriteActivity(authOk ? "Official CLI reports local authentication configured." : "Local authentication not confirmed; consult official support if needed.");
                Stage(4, "4 / 6   Check selected network route");
                WriteActivity(profile.Description + " | Windows curl | TLS verification enabled");
                bool localReady = await Task.Run(delegate { return profile.CheckLocalListener(1500, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if (!localReady) throw new InvalidOperationException("The selected local HTTP proxy is not accepting TCP connections. Start the configured proxy or review its port. No fallback route attempted.");
                bool websiteWarning=false;
                foreach (Uri endpoint in endpoints)
                {
                    HttpsProbe result = await Task.Run(delegate { return profile.Probe(endpoint, own.Token); }, own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    WriteActivity("["+selectedTool+"] "+endpoint.Host + ": " + result.Detail+"; origin status="+result.Status+"; proxy CONNECT="+result.ConnectStatus);
                    if(result.TransientTransportFailure&&!IsAdvisoryWebsiteFailure(selectedTool,profile.IsDirect?"Direct":selectedMode,endpoint,result))
                    {
                        WriteActivity("Temporary transport interruption. One bounded recheck on the same selected route.");
                        await Task.Delay(1500,own.Token);
                        RouteProfile retryRoute=await Task.Run(delegate{return RouteProfile.Select(selectedMode,manual,endpoints);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        if(!profile.SameRoute(retryRoute))throw new InvalidOperationException("Configured route changed. Verify again.");
                        result=await Task.Run(delegate{return profile.Probe(endpoint,own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        WriteActivity("["+selectedTool+"] "+endpoint.Host+" recheck: "+result.Detail+"; origin status="+result.Status+"; proxy CONNECT="+result.ConnectStatus);
                    }
                    if (!result.Reachable)
                    {
                        if(IsAdvisoryWebsiteFailure(selectedTool,profile.IsDirect?"Direct":selectedMode,endpoint,result))
                        {
                            websiteWarning=true;
                            WriteActivity("[codex] Public website transport check incomplete. Collecting official diagnostics on the unchanged route; this is not a successful connection.");
                            continue;
                        }
                        status.Text = result.ExitCode==28?"Network request timed out. Review diagnostic details.":endpoint.Host + ": " + result.Detail;
                        Stage(0, "Endpoint check stopped");
                        WriteActivity("No alternate route or automatic retry will be attempted. Consult the provider's official support and access policies if access was denied.");
                        return;
                    }
                }
                Stage(5, "5 / 6   Provider diagnostics and route recheck");
                bool doctorOk = false;
                if (selectedTool == "codex")
                {
                    WriteActivity("Running official Codex network diagnostics...");
                    ProcessStartInfo doctorInfo = CliPathGuard.Create(exe, "doctor --network-only --json", false, Environment.SystemDirectory,searchPath);
                    profile.Apply(doctorInfo);
                    ProbeResult doctor = await Task.Run(delegate { return DiagnosticRunner.Run(doctorInfo, 65000, own.Token); }, own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    string diagnostic=ProviderDiagnostics.CodexJsonSummary(doctor,out doctorOk);
                    WriteActivity("[codex] Doctor: "+diagnostic);
                    if(!doctorOk)WriteActivity("[codex] Readiness unconfirmed. Review official network diagnostics; no account or route change attempted.");
                }
                if(websiteWarning&&(!authOk||!doctorOk))
                {
                    status.Text="Public website check failed; official Codex readiness not confirmed.";
                    Stage(0,"Endpoint check stopped");
                    WriteActivity("Launch withheld. Review the official diagnostics; no alternate route.");return;
                }
                own.Token.ThrowIfCancellationRequested();
                RouteProfile current = await Task.Run(delegate { return RouteProfile.Select(selectedMode, manual, endpoints); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if (!profile.SameRoute(current)) throw new InvalidOperationException("Configured route changed during diagnostics. Recheck before launch.");
                if (!guard.TryComplete(generation)) throw new OperationCanceledException();
                verifiedRoute = profile; verifiedSearchPath=searchPath;verifiedExe = exe; verifiedFolder = full; verifiedAuth = authOk; verifiedDoctor = doctorOk;verifiedWebsiteWarning=websiteWarning;
                launch.Enabled = false; // RenderUpdate exposes explicit troubleshooting only when idle and fresh.
                routeSummary.Text=selectedMode+" route • Checks completed";
                RefreshClients();
                desktop.Enabled=DesktopAvailable();
                status.Text = (websiteWarning?"Public website transport check incomplete; official Codex diagnostics passed on the selected route. ":selectedTool == "codex" && doctorOk ? "Codex network checks passed. " : "HTTPS reachable; tool network readiness not fully verified. ") +
                    (authOk ? "Local auth configured. " : "Auth not confirmed. ") + "No model request was sent.";
                Stage(6, "6 / 6   Checks finished - review status");
                WriteActivity("Connection check expires in 120 seconds. No raw authentication output was logged.");
                WriteActivity("["+selectedTool+"] Readiness check finished. Explicit Open action required; no client started.");
            }
            catch (OperationCanceledException) { if (!closing) { status.Text = "Check cancelled or invalidated. Verify again."; Stage(0, "Cancelled"); } }
            catch (Exception ex) { if (!closing) { string detail=ex is InvalidOperationException || ex is ArgumentException ? ex.Message : "Diagnostic error: " + ex.GetType().Name; status.Text=detail; Stage(0, "Check failed"); WriteActivity("["+selectedTool+"] "+detail); } }
            finally
            {
                EndActivity(CurrentCheck.Stage=="Cancelled"?"Cancelled":CurrentCheck.Status);
                active = null; own.Dispose();
                if (!closing) { scan.Enabled = daily.Enabled = readinessButton.Enabled = true; cancel.Enabled = false; RenderUpdate();
                    if(offerInstall&&!offlineMode&&tool.SelectedIndex==1&&mode.Text=="System"&&CurrentCheck.Stage=="Client discovery failed"){ShowPage("Connection");InstallMissingClaude();}
                }
            }
        }
        internal static string SelfTestTrace;
        private static void TraceTest(string stage)
        {
            if(SelfTestTrace!=null)File.AppendAllText(SelfTestTrace,stage+Environment.NewLine);
        }
        internal static bool OfflineSmokeTest()
        {
            TraceTest("Vector mark rendering");
            foreach(int size in new[]{16,34,48,68,128})
            using(var bitmap=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using(var graphics=Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);WorkspaceBrand.DrawMark(graphics,new Rectangle(0,0,size,size));
                if(bitmap.GetPixel(0,0).A!=0||bitmap.GetPixel(size/2,size/2).A==0)return false;
            }
            TraceTest("Policy fixtures");
            string fixture=Path.Combine(Path.GetTempPath(),"vaumis-install-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(fixture);
            try
            {
                string fake=Path.Combine(fixture,"winget.exe");File.WriteAllText(fake,"fixture");
                var install=ClaudeInstallCommand(fake);
                if(install.FileName!=fake||install.UseShellExecute||!install.Arguments.Contains("--id Anthropic.ClaudeCode --exact --source winget --scope user")||install.Arguments.Contains("--force")||install.Arguments.Contains("--ignore-security-hash"))return false;
                bool rejected=false;try{ClaudeInstallCommand(Path.Combine(fixture,"other.exe"));}catch(InvalidOperationException){rejected=true;}if(!rejected)return false;
            }
            finally{Directory.Delete(fixture,true);}
            if(CombinedTone("neutral","error")!="error"||CombinedTone("success","warning")!="warning"||CombinedTone("error","busy")!="busy"||CombinedTone("neutral","neutral")!="neutral")return false;
            if(ConnectionTone(true,true,false,false)!="neutral"||ConnectionTone(false,true,true,false)!="busy"||ConnectionTone(true,true,true,false)!="success"||ConnectionTone(true,false,true,false)!="warning"||ConnectionTone(true,true,true,true)!="warning")return false;
            if(RepairVersion("{\"name\":\"@openai/codex\",\"version\":\"0.173.0\",\"bin\":{\"codex\":\"bin/codex.js\"}}")!="0.173.0")return false;
            if(RepairVersion("{\"name\":\"@anthropic-ai/claude-code\",\"version\":\"2.1.334\",\"bin\":{\"claude\":\"cli.js\"}}","claude")!="2.1.334")return false;
            if(RepairVersion("{\"name\":\"@anthropic-ai/claude-code\",\"version\":\"2.1.334\",\"bin\":{\"claude\":\"../unsafe.js\"}}","claude")!=null)return false;
            foreach(string invalid in new[]{"{}","{\"name\":\"@openai/codex\",\"version\":\"latest\"}","{\"name\":\"@openai/codex\",\"version\":\"1.2.3 & x\",\"bin\":{\"codex\":\"bin/codex.js\"}}"})if(RepairVersion(invalid)!=null)return false;
            if(!MissingCodexDependency(new ProbeResult{ExitCode=1,OutputComplete=true,Output="Missing optional dependency @openai/codex-win32-x64"})||MissingCodexDependency(new ProbeResult{ExitCode=1,OutputComplete=false,Output="Missing optional dependency @openai/codex-win32-x64"}))return false;
            if(ValidRouteInput("Manual","")||ValidRouteInput("Manual","https://example.org:443")||ValidRouteInput("Manual","http://user:pass@example.org:8080")||!ValidRouteInput("Manual","http://127.0.0.1:8080")||!ValidRouteInput("Direct","")||!ValidRouteInput("System",""))return false;
            var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            if(NextUpdateCheck(now,false,true,true)!=DateTime.MaxValue||NextUpdateCheck(now,true,false,true)!=now.AddMinutes(15)||NextUpdateCheck(now,true,true,false)!=now.AddMinutes(25)||NextUpdateCheck(now,true,false,false)!=now.AddHours(12))return false;
            var publicSite=new Uri("https://chatgpt.com/");
            var tcpFailure=new HttpsProbe(0,0,7,"fixture");
            if(!IsAdvisoryWebsiteFailure("codex","Direct",publicSite,tcpFailure)||
                IsAdvisoryWebsiteFailure("claude","Direct",publicSite,tcpFailure)||
                IsAdvisoryWebsiteFailure("codex","System",publicSite,tcpFailure)||
                IsAdvisoryWebsiteFailure("codex","Manual",publicSite,tcpFailure)||
                IsAdvisoryWebsiteFailure("codex","Direct",new Uri("https://auth.openai.com/"),tcpFailure))return false;
            foreach(int status in new[]{403,407,429,451,503})
                if(IsAdvisoryWebsiteFailure("codex","Direct",publicSite,new HttpsProbe(status,0,0,"fixture")))return false;
            foreach(int exit in new[]{35,60})
                if(IsAdvisoryWebsiteFailure("codex","Direct",publicSite,new HttpsProbe(0,0,exit,"fixture")))return false;
            foreach(string route in new[]{"Direct","System","Manual"})
            {
                if(!IsAdvisoryWebsiteFailure("codex",route,publicSite,new HttpsProbe(0,0,28,"fixture")))return false;
                if(IsAdvisoryWebsiteFailure("codex",route,publicSite,new HttpsProbe(0,407,28,"fixture"))||
                   IsAdvisoryWebsiteFailure("codex",route,publicSite,new HttpsProbe(403,200,28,"fixture"))||
                   IsAdvisoryWebsiteFailure("codex",route,new Uri("https://auth.openai.com/"),new HttpsProbe(0,0,28,"fixture")))return false;
            }
            TraceTest("Recovery fixtures");
            if(!RecoveryFixtureTest())return false;
            TraceTest("Independent wide/compact layout fixture");
            using(var page=new WorkspacePage{Padding=new Padding(24,22,24,12)})
            {
                var layout=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=1};
                var button=new WorkspaceButton{Text="Fixture",Dock=DockStyle.Fill};
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.Controls.Add(button,0,0);
                page.Attach(layout);
                foreach(var rtl in new[]{RightToLeft.No,RightToLeft.Yes})
                {
                    page.RightToLeft=rtl;
                    page.Size=new Size(1600,900);page.PerformLayout();
                    if(page.Width!=1600||page.ContentWidth<700||page.ContentWidth>900||button.Width>900)return false;
                    page.Size=new Size(520,440);page.PerformLayout();
                    if(page.Width!=520||page.ContentWidth>520-48||page.ContentWidth<400||button.Width>page.ContentWidth)return false;
                }
            }
            TraceTest("Construct hidden dashboard");
            using (Dashboard d = new Dashboard(true))
            {
                TraceTest("Hidden dashboard layout");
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
                TraceTest("Language matrix");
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
                TraceTest("Route input matrix");
                d.mode.SelectedIndex = 1;
                if (!d.proxy.Enabled || d.launch.Enabled || d.desktop.Enabled||d.daily.Enabled||d.scan.Enabled) return false;
                d.proxy.Text="http://127.0.0.1:8080";
                if(!d.daily.Enabled||!d.scan.Enabled)return false;
                d.proxy.Text="";if(d.daily.Enabled||d.scan.Enabled)return false;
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
                TraceTest("Shown-window action test");
                return UserActionSmokeTest();
            }
        }
        private static bool RecoveryFixtureTest()
        {
            string root=Path.Combine(Path.GetTempPath(),"vaumis-recovery-fixture-"+Guid.NewGuid().ToString("N"));
            string project=Path.Combine(root,"project"),stage=Path.Combine(root,"stage");
            Directory.CreateDirectory(project);Directory.CreateDirectory(stage);
            try
            {
                string original=Path.Combine(root,"original.txt");File.WriteAllText(original,"unchanged");
                foreach(string client in new[]{"codex","claude"})
                {
                    string package=Path.Combine(stage,"node_modules",OfficialNpmPackage(client).Replace('/','\\'),"package.json");
                    Directory.CreateDirectory(Path.GetDirectoryName(package));
                    string entry=client=="codex"?"bin/codex.js":"cli.js";
                    File.WriteAllText(package,"{\"name\":\""+OfficialNpmPackage(client)+"\",\"version\":\"1.2.3\",\"bin\":{\""+client+"\":\""+entry+"\"}}");
                    if(ReadRepairVersion(package,client)!="1.2.3"||CliPathGuard.Resolve(client,stage,project)!=null)return false;
                    string shim=Path.Combine(stage,client+".cmd");
                    string output=client=="codex"?"codex-cli 1.2.3":"1.2.3 (Claude Code)";
                    File.WriteAllText(shim,"@echo off\r\necho "+output+"\r\necho synthetic warning 1>&2\r\nexit /b 0\r\n");
                    string candidate=CliPathGuard.Resolve(client,stage,project);
                    if(candidate!=shim||!CheckRecoveredCli(candidate,null,"1.2.3",CancellationToken.None,client).GetAwaiter().GetResult())return false;
                    if(CheckRecoveredCli(candidate,null,"9.9.9",CancellationToken.None,client).GetAwaiter().GetResult())return false;
                    using(var cancelled=new CancellationTokenSource())
                    {
                        cancelled.Cancel();bool rejected=false;
                        try{CheckRecoveredCli(candidate,null,"1.2.3",cancelled.Token,client).GetAwaiter().GetResult();}catch(OperationCanceledException){rejected=true;}
                        if(!rejected)return false;
                    }
                    File.WriteAllText(package,new string('x',16385));if(ReadRepairVersion(package,client)!=null)return false;
                }
                return File.ReadAllText(original)=="unchanged";
            }
            finally{Directory.Delete(root,true);}
        }
        // Explicit offline render command for CI review, using fixtures only (no user preferences).
        internal static void RenderWorkspacePreview(string output)
        {
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"render-dimensions.csv"),"language,theme,page,requested_width,requested_height,actual_width,actual_height"+Environment.NewLine);
            using(var d=new Dashboard(true))
            {
                d.folder.Text=Environment.SystemDirectory;
                d.selectedClient.Text="Installation not checked.";
                d.status.Text="Check the selected environment to begin.";
                d.StartPosition=FormStartPosition.Manual;
                d.Location=new Point(10,10);
                d.Show();
                foreach(var size in new[]{new Size(1100,740),new Size(820,600),new Size(1920,1080)})
                {
                d.Size=size;
                foreach(var code in new[]{"en","fa"})
                {
                    d.language.SelectedIndex=UiLanguage.Index(code);
                    foreach(var palette in new[]{"Dark","Light"})
                    {
                        d.theme.SelectedItem=palette;
                        foreach(var page in new[]{"Home","Home-Claude","Connection","Clients","Settings"})
                        {
                            d.tool.SelectedIndex=page=="Home-Claude"?1:0;
                            string actualPage=page=="Home-Claude"?"Home":page;
                            d.ShowPage(actualPage);d.PerformLayout();Application.DoEvents();
                            if(actualPage=="Home")
                            {
                                bool claude=page=="Home-Claude";
                                if(d.openAiActions.Visible==claude||d.anthropicActions.Visible!=claude||d.desktopHome.Visible==claude||d.claudeOpen.Visible!=claude)
                                    throw new InvalidOperationException("Provider workspace visibility is inconsistent.");
                            }
                            var actual=(WorkspacePage)d.pages[actualPage];
                            if(actual.ContentWidth<=0||actual.ContentWidth>actual.ClientSize.Width||actual.ContentWidth>900)throw new InvalidOperationException("Workspace width outside render bounds.");
                            using(var image=new Bitmap(d.Width,d.Height))
                            {
                                d.DrawToBitmap(image,new Rectangle(0,0,image.Width,image.Height));
                                image.Save(Path.Combine(output,code+"-"+palette+"-"+page+"-"+size.Width+".png"),System.Drawing.Imaging.ImageFormat.Png);
                                File.AppendAllText(Path.Combine(output,"render-dimensions.csv"),code+","+palette+","+page+","+size.Width+","+size.Height+","+image.Width+","+image.Height+Environment.NewLine);
                            }
                        }
                    }
                }
                }
                d.Close();
            }
        }
        private static bool UserActionSmokeTest()
        {
            int check=0,checkAndLaunch=0,open=0,graphical=0;
            using(var d=new Dashboard(true,delegate(bool run){if(run)checkAndLaunch++;else check++;},delegate{open++;},delegate{graphical++;}))
            {
                d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-2000,-2000);
                TraceTest("Show window");
                d.Show();Application.DoEvents();d.ShowPage("Home");
                TraceTest("Window shown");
                d.Size=new Size(1920,1080);d.PerformLayout();Application.DoEvents();
                if(((WorkspacePage)d.pages["Home"]).ContentWidth>900||d.daily.Width>900||d.chooseCodex.Width>450||d.chooseClaude.Width>450)return false;
                d.Size=new Size(820,600);d.PerformLayout();Application.DoEvents();
                if(((WorkspacePage)d.pages["Home"]).ContentWidth>d.pages["Home"].ClientSize.Width)return false;
                d.Size=new Size(1100,740);d.PerformLayout();Application.DoEvents();
                if(d.smallWindowIcon==null||d.largeWindowIcon==null||SendMessage(d.Handle,0x007F,IntPtr.Zero,IntPtr.Zero)!=d.smallWindowIcon.Handle||SendMessage(d.Handle,0x007F,new IntPtr(1),IntPtr.Zero)!=d.largeWindowIcon.Handle)return false;
                if(!d.ShowIcon||d.Icon==null||!d.daily.Visible||d.scan.Visible||!d.daily.Enabled||!d.mode.Visible||!d.folder.Visible||d.tool.Visible)return false;
                if(!d.chooseCodex.Visible||!d.chooseClaude.Visible||!d.chooseCodex.SelectedClient||d.chooseClaude.SelectedClient||!d.desktopHome.Visible||!d.desktopHome.Enabled)return false;
                var toolGrid=d.desktopCheck.Parent as TableLayoutPanel;
                if(toolGrid==null||toolGrid.RowCount!=4||toolGrid.ColumnCount!=3||d.claudeCheck.Visible)return false;
                foreach(string lang in new[]{"fa","en"})
                {
                    d.SetLanguage(lang);Application.DoEvents();
                    foreach(int row in new[]{0,2})
                    {
                        Control caption=toolGrid.GetControlFromPosition(0,row),checkButton=toolGrid.GetControlFromPosition(1,row),openButton=toolGrid.GetControlFromPosition(2,row);
                        if(caption==null||checkButton==null||openButton==null||checkButton.Top!=openButton.Top||
                            Math.Abs((caption.Top+caption.Height/2)-(checkButton.Top+checkButton.Height/2))>4||
                            checkButton.Bounds.IntersectsWith(openButton.Bounds)||checkButton.Width<90||openButton.Width<90)return false;
                    }
                }

                d.desktopHome.PerformClick();if(graphical!=1||checkAndLaunch!=0||open!=0)return false;
                d.chooseClaude.PerformClick();if(d.tool.Text!="Claude Code"||d.chooseCodex.SelectedClient||!d.chooseClaude.SelectedClient||d.desktopHome.Visible||d.daily.Visible||!d.claudeCheck.Visible)return false;
                d.chooseCodex.PerformClick();if(d.tool.Text!="Codex CLI"||!d.chooseCodex.SelectedClient||d.chooseClaude.SelectedClient)return false;
                d.quickTheme.PerformClick();if(d.theme.Text!="Light")return false;d.quickTheme.PerformClick();if(d.theme.Text!="Dark")return false;
                d.mode.SelectedItem="Manual";if(d.daily.Enabled||d.desktopHome.Enabled)return false;d.desktopHome.PerformClick();if(graphical!=1)return false;d.proxy.Text="http://127.0.0.1:8080";if(!d.daily.Enabled)return false;d.mode.SelectedItem="System";
                d.status.Text="Synthetic fault";d.Stage(0,"Check failed");if(d.readinessSummary.Text!="Review check results"||d.connectionTone!="error"||d.codexStateText.Text!="Synthetic fault")return false;d.Invalidate("Synthetic invalidation");
                d.daily.PerformClick();d.ShowPage("Connection");if(!d.scan.Visible||!d.scan.Enabled||d.scan.Text!="Check Codex CLI"||!d.desktopDetailsCheck.Visible||!d.desktopDetailsOpen.Visible)return false;d.scan.PerformClick();
                d.status.Text="Synthetic result";if(d.diagnosticStatus.Text!="Synthetic result")return false;
                d.sessionStatus.Text="Latest CLI process ended.";d.ShowPage("Home");if(!d.homeSession.Visible||d.homeSession.Text!="Latest CLI process ended.")return false;
                d.chooseClaude.PerformClick();if(d.homeSession.Visible)return false;d.chooseCodex.PerformClick();if(!d.homeSession.Visible||d.homeSession.Text!="Latest CLI process ended.")return false;d.ShowPage("Connection");
                if(checkAndLaunch!=0||check!=2||d.launch.Enabled)return false;
                long generation=d.guard.Begin();
                if(!d.guard.TryComplete(generation))return false;
                d.verifiedRoute=new RouteProfile(null);d.verifiedExe="synthetic";d.verifiedAuth=false;d.verifiedDoctor=false;
                d.RenderUpdate();
                if(((WorkspaceButton)d.daily).StatusTone!="warning")return false;
                d.verifiedAuth=true;d.verifiedDoctor=true;d.RenderUpdate();
                if(((WorkspaceButton)d.daily).StatusTone!="success"||d.codexStateText.Text!="HTTP and WebSocket verified; model not tested.")return false;
                if(!d.launch.Enabled)return false;
                d.launch.PerformClick();if(open!=1)return false;
                d.ShowPage("Home");d.codexOpen.PerformClick();if(open!=2||d.claudeOpen.Enabled)return false;
                d.chooseClaude.PerformClick();d.claudeCheck.PerformClick();if(check!=3||open!=2||!d.codexOpen.Enabled||d.claudeOpen.Enabled||d.codexOpen.Visible)return false;
                using(var pending=new CancellationTokenSource()){d.active=pending;d.CancelCurrentCheck();if(!pending.IsCancellationRequested||!d.codexState.Guard.IsFresh())return false;d.active=null;d.RenderUpdate();}
                d.ShowPage("Connection");
                d.RecordLaunchFailure("CLI could not be started. Verify again.","synthetic Win32 error 5");
                if(!d.codexState.Guard.IsFresh()||d.claudeState.Stage!="Check failed"||!d.log.Text.Contains("[claude] CLI launch stopped: synthetic Win32 error 5"))return false;
                if(!d.log.Visible||d.mode.Visible||d.folder.Visible||d.desktopDetailsCheck.Visible||d.desktopDetailsOpen.Visible||d.scan.Text!="Check Claude Code")return false;
                d.BeginActivity("claude",true,"Checking repair eligibility");d.Stage(2,"2 / 6   Verify client startup");d.SetActivityStep("Validating recovered client");
                if(!d.activityOwner.Visible||!d.activityStep.Visible||!d.activityProgress.Visible||d.activityProgress.Value!=2||d.activityOwner.Text!="Claude Code"||d.activityStep.Text!="Validating recovered client"||!d.log.Text.Contains("[claude] Validating recovered client"))return false;
                d.activityLastHeartbeat=-10000;d.RenderActivityClock();if(!d.log.Text.Contains("[claude] Operation still running"))return false;
                d.EndActivity("Cancelled");if(d.activityRunning||d.activityClock.IsRunning||d.activityStep.Text!="Cancelled"||!d.log.Text.Contains("[claude] Cancelled"))return false;
                d.BeginActivity("desktop",false,"Checking official Desktop registration");if(d.activityProgress.Visible||d.activityOwner.Text!="Codex Desktop")return false;d.EndActivity("Desktop found; connection not verified.");
                d.Stage(0,"Client discovery failed");d.RenderUpdate();if(!d.installClaudeDetails.Visible||!d.installClaudeDetails.Enabled)return false;
                d.ShowPage("Home");if(!d.installClaude.Visible)return false;d.mode.SelectedItem="Manual";d.RenderUpdate();if(d.installClaude.Enabled)return false;d.mode.SelectedItem="System";
                d.ShowPage("Settings");d.ShowSettingsSection("Privacy and diagnostics");
                if(!d.autoRepair.Visible||!d.autoRepairClaude.Visible||d.autoRepair.Checked||d.autoRepairClaude.Checked)return false;
                d.ShowSettingsSection("Software updates");
                if(!d.checkUpdate.Visible||!d.checkUpdate.Enabled)return false;
                d.Invalidate("Synthetic invalidation");if(d.launch.Enabled)return false;
                TraceTest("Close shown window");
                d.Close();TraceTest("Shown-window test complete");return true;
            }
        }
        private bool DesktopAvailable()
        {return !closing&&active==null&&!updating&&!launchPending&&(mode.Text=="System"||mode.Text=="Direct");}
        private void OpenDesktopRepair()
        {
            if(closing||active!=null||updating||launchPending||tool.SelectedIndex!=0||!desktopRepairSuggested)return;
            try{Process.Start(new ProcessStartInfo("ms-settings:appsfeatures"){UseShellExecute=true});Write("[desktop] Windows installed apps opened. Select Codex > Advanced options > Repair, if offered. Do not select Reset. Recheck afterward; no repair success assumed.");}
            catch(Exception){Write("[desktop] Could not open Windows settings. Use Installed apps > Codex > Advanced options > Repair, if available.");}
        }
        private async void CheckDesktop()
        {
            if(!DesktopAvailable())return;
            var own=new CancellationTokenSource();active=own;desktopChecking=true;desktopRegistration=null;desktopRepairSuggested=false;cancel.Enabled=true;BeginActivity("desktop",false,"Checking official Desktop registration");RenderUpdate();
            try
            {
                var result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(closing)return;
                desktopRegistration=DesktopActivation.SelectId(result);
                desktopTone=desktopRegistration==null?"error":"warning";
                desktopEvidence=desktopRegistration==null?"Desktop verification expired or unavailable.":"Desktop found; connection not verified.";
                WriteActivity(desktopRegistration==null?"Official Desktop registration unavailable.":"Official Desktop registration found. No app opened.");
                SetActivityStep("Checking Windows package health");
                var package=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.HealthCheck(),15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                string health=DesktopActivation.PackageHealth(package);
                WriteActivity("Windows package health: "+health+"; read-only query.");
                if(health=="unhealthy"||health=="missing"||desktopRegistration==null)
                {
                    desktopTone="error";desktopRepairSuggested=true;desktopEvidence="Desktop package or registration needs attention.";
                    WriteActivity("Use Windows app repair if available; no reset, removal or account change performed.");return;
                }
                if(health=="unknown")WriteActivity("Package health inconclusive; continuing network diagnosis without assuming package is healthy.");
                SetActivityStep("Checking Windows network access");
                // The Desktop broker does not inherit launcher CLI settings. Inspect the OS-configured route only; this cannot establish Desktop session authentication.
                var endpoints=new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")};
                RouteProfile profile=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                WriteActivity("Windows configured route: "+profile.Description+" | TLS verification enabled");
                bool listener=await Task.Run(delegate{return profile.CheckLocalListener(1500,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!listener){desktopTone="error";desktopEvidence="Configured local proxy is unavailable.";WriteActivity("Configured local proxy is unavailable; no route change attempted.");return;}
                foreach(var endpoint in endpoints)
                {
                    WriteActivity("Checking "+endpoint.Host+" on configured Windows route.");
                    HttpsProbe probe=await Task.Run(delegate{return profile.Probe(endpoint,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    WriteActivity(endpoint.Host+": "+probe.Detail+"; origin status="+probe.Status+"; proxy CONNECT="+probe.ConnectStatus);
                    if(probe.TransientTransportFailure)
                    {
                        WriteActivity("Transient transport interruption. One recheck on unchanged Windows route.");
                        await Task.Delay(1500,own.Token);
                        RouteProfile recheck=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        if(!profile.SameRoute(recheck))throw new InvalidOperationException("Windows route changed during diagnostics.");
                        probe=await Task.Run(delegate{return profile.Probe(endpoint,own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        WriteActivity(endpoint.Host+" recheck: "+probe.Detail+"; origin status="+probe.Status+"; proxy CONNECT="+probe.ConnectStatus);
                    }
                    if(!probe.Reachable){desktopTone="error";desktopEvidence=probe.ExitCode==28?"Network request timed out. Review diagnostic details.":"Windows network check failed; Desktop session not verified.";return;}
                }
                desktopEvidence="Windows HTTPS verified; Desktop session not verified.";
                desktopRepairSuggested=true;
                WriteActivity("No confirmed network or package fault to repair automatically. If Desktop still fails, inspect its own error or use Windows Repair (not Reset).");
            }
            catch(OperationCanceledException){desktopTone="neutral";}
            catch(Exception){desktopTone="error";desktopEvidence=desktopRegistration==null?"Desktop verification expired or unavailable.":"Windows network check failed; Desktop session not verified.";if(!closing)WriteActivity("Desktop diagnostic failed; no alternate route attempted.");}
            finally{EndActivity(desktopTone=="neutral"?"Cancelled":desktopEvidence);desktopChecking=false;active=null;own.Dispose();if(!closing){cancel.Enabled=false;RenderUpdate();}}
        }
        private async void OpenDesktop(bool explicitHome)
        {
            if(!DesktopAvailable())return;
            if(!explicitHome&&MessageBox.Show(this,L("Windows opens the registered Codex app using its own network settings. The launcher cannot verify Desktop proxy inheritance, login or connection. Existing sessions are not restarted. Open the app?"),L("Open Codex Desktop"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            if(!DesktopAvailable())return;
            var own=new CancellationTokenSource();active=own;desktopChecking=true;
            BeginActivity("desktop",false,"Opening official Desktop");
            scan.Enabled=daily.Enabled=readinessButton.Enabled=false;cancel.Enabled=true;RenderUpdate();
            try
            {
                string id=desktopRegistration;
                if(!DesktopActivation.IsSupportedId(id))
                {
                    ProbeResult result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),15000,own.Token);},own.Token);
                    id=DesktopActivation.SelectId(result);
                }
                own.Token.ThrowIfCancellationRequested();
                if(closing||mode.Text=="Manual")return;
                if(id==null)
                {
                    desktopTone="error";desktopRegistration=null;desktopEvidence="Desktop verification expired or unavailable.";WriteActivity("[desktop] Official Desktop registration unavailable; no CLI fallback.");
                    return;
                }
                await DesktopActivation.RequestAsync(id,own.Token);
                if(closing)return;
                desktopRegistration=id;if(desktopTone=="neutral"){desktopTone="warning";desktopEvidence="Desktop found; connection not verified.";}
                WriteActivity("Official graphical app activation accepted. No CLI launched; Desktop network and model status not verified.");
            }
            catch(OperationCanceledException){desktopTone="neutral";}
            catch(Exception){desktopTone="error";desktopRegistration=null;desktopEvidence="Desktop activation failed. Use the official Start menu.";if(!closing)WriteActivity("[desktop] Activation failed; no alternate executable launched.");}
            finally
            {
                EndActivity(desktopTone=="neutral"?"Cancelled":desktopEvidence);
                desktopChecking=false;active=null;own.Dispose();
                if(!closing){scan.Enabled=daily.Enabled=readinessButton.Enabled=true;cancel.Enabled=false;RenderUpdate();}
            }
        }
        private async void Launch()
        {
            if(active!=null||updating||launchPending)return;
            string selectedTool = tool.Text == "Codex CLI" ? "codex" : "claude";
            if (!DailyLaunchPolicy.CanLaunchAfterCheck(selectedTool, guard.IsFresh(), verifiedAuth, verifiedDoctor))
            {
                if (!guard.IsFresh()) { RecordLaunchFailure("Check expired. Verify again.","verification expired before open"); return; }
                if (MessageBox.Show(this,L("Required checks are not confirmed. Open the official CLI for manual troubleshooting only?"),L("Unconfirmed readiness"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            }
            if(verifiedWebsiteWarning&&MessageBox.Show(this,L("The public website check failed, but official Codex diagnostics passed on the selected route. Open the official client?"),L("Unconfirmed readiness"),MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
            await LaunchVerified();
        }
        private async Task LaunchVerified()
        {
            if(launchPending)return;
            if (verifiedRoute == null || !guard.IsFresh()) { RecordLaunchFailure("Check expired. Verify again.","verification unavailable before launch"); return; }
            launchPending=true;RenderUpdate();
            try
            {
                string executable=verifiedExe,project=verifiedFolder,path=verifiedSearchPath;
                RouteProfile initial=verifiedRoute;
                ProcessStartInfo psi=await Task.Run(delegate{var p=CliPathGuard.Create(executable,"",true,project,path);initial.Apply(p);return p;});
                if(closing)return;
                if(verifiedRoute!=initial||!guard.IsFresh()){RecordLaunchFailure("Check expired. Verify again.","verification invalidated during launch preparation");return;}
                var destinations=tool.Text=="Codex CLI"?new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")}:new[]{new Uri("https://api.anthropic.com/"),new Uri("https://claude.ai/")};
                string chosenMode=mode.Text,chosenProxy=proxy.Text;
                RouteProfile expected=verifiedRoute;
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,destinations);});
                if(closing)return;
                if(verifiedRoute!=expected||mode.Text!=chosenMode||proxy.Text!=chosenProxy||!guard.IsFresh()){RecordLaunchFailure("Check expired. Verify again.","verification invalidated during launch route check");return;}
                if(!expected.SameRoute(current)){Write("["+ (tool.SelectedIndex==1?"claude":"codex")+"] CLI launch stopped: configured route changed.");Invalidate("Configured route changed. Verify again.");return;}
                Task<int?> observation;
                var watch=new CancellationTokenSource();
                try{DiagnosticRunner.StartInteractiveTracked(psi,watch.Token,out observation);}
                catch{watch.Dispose();throw;}
                ClientCheck owner=CurrentCheck;
                if(owner.SessionWatch!=null)owner.SessionWatch.Cancel();
                owner.SessionWatch=watch;
                int request=++owner.LaunchGeneration;
                sessionStatus.Text="Latest CLI process is running; model connectivity is not continuously verified.";
                status.Text = "CLI process started. Actual account and model status are shown by the official client.";
                Write("CLI start requested; existing sessions not modified. The new console may have its own Windows taskbar icon.");
                ObserveLaunch(observation,owner,request,watch);
            }
            catch(Exception ex)
            {
                if(!closing)
                {
                    var native=ex as System.ComponentModel.Win32Exception;
                    RecordLaunchFailure("CLI could not be started. Verify again.",ex.GetType().Name+(native==null?"":"; Win32 error "+native.NativeErrorCode));
                }
            }
            finally{launchPending=false;if(!closing)RenderUpdate();}
        }
        private void RecordLaunchFailure(string message,string detail)
        {
            if(closing)return;
            string client=tool.SelectedIndex==1?"claude":"codex";
            CurrentCheck.Reset();status.Text=message;
            routeSummary.Text=mode.Text+" route • Not verified";
            Stage(0,"Check failed");
            Write("["+client+"] CLI launch stopped: "+detail+". No other tool or session modified.");
            RefreshClients();RenderUpdate();
        }
        private async void ObserveLaunch(Task<int?> observation,ClientCheck owner,int request,CancellationTokenSource watch)
        {
            try
            {
                int? exit=await observation;
                if(closing||IsDisposed||request!=owner.LaunchGeneration||watch.IsCancellationRequested)return;
                if(exit.HasValue)
                {
                    owner.Session=exit.Value==0?"Latest CLI process ended.":DiagnosticRunner.IsConsoleControlExit(exit.Value)?"CLI console interrupted; source unknown.":"Latest CLI process ended with an error. Review diagnostics.";
                    if(CurrentCheck==owner)sessionStatus.Text=owner.Session;
                    Write("["+(owner==codexState?"codex":"claude")+"] CLI process exited; exit code "+exit.Value+"; "+DiagnosticRunner.DescribeInteractiveExit(exit.Value)+". No automatic restart; other sessions unaffected.");
                }
            }
            catch(Exception){if(!closing&&!IsDisposed&&request==owner.LaunchGeneration){owner.Session="Session observation unavailable.";if(CurrentCheck==owner)sessionStatus.Text=owner.Session;Write("Console process observation unavailable.");}}
            finally{if(owner.SessionWatch==watch)owner.SessionWatch=null;watch.Dispose();}
        }
    }
    internal static class Program
    {
        [STAThread] private static int Main(string[] args)
        {
            bool selfTest=args.Length==1&&args[0]=="--self-test";
            if(selfTest)Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (selfTest)
            {
                string report=System.Reflection.Assembly.GetExecutingAssembly().Location+".self-test.log";
                try
                {
                    if (!RouteProfile.IsReachableStatus(401) || RouteProfile.IsReachableStatus(403)) return 1;
                    File.WriteAllText(report,"Self-test started"+Environment.NewLine);
                    Dashboard.SelfTestTrace=report;
                    bool passed=Dashboard.OfflineSmokeTest();
                    File.AppendAllText(report,passed?"PASS":"FAIL: offline assertions");
                    return passed?0:2;
                }
                catch(Exception ex)
                {
                    try{File.AppendAllText(report,ex.ToString());}catch(IOException){}catch(UnauthorizedAccessException){}
                    return 3;
                }
            }
            if(args.Length==2&&args[0]=="--ui-preview")
            {
                Dashboard.RenderWorkspacePreview(args[1]);return 0;
            }
            Application.Run(new Dashboard());
            return 0;
        }
    }
}

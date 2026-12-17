using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private readonly WorkspaceLog log = new WorkspaceLog();
        private readonly WorkspaceScrollRail logRail=new WorkspaceScrollRail{AccessibleName="Diagnostic report scroll"};
        private Control proxyRouteRow;
        private readonly WorkspaceButton chooseCodex=new WorkspaceButton{Text="Codex",Provider="OpenAI",Glyph="Clients"},chooseClaude=new WorkspaceButton{Text="Claude Code CLI",Provider="Anthropic",Glyph="Claude"};
        private readonly WorkspaceButton chooseOpenBot=new WorkspaceButton{Text="OpenBot",Provider="Synthetify Labs",Glyph="OpenBot"};
        private readonly WorkspaceButton openBotCheck=new WorkspaceButton{Text="Check connection",Glyph="Plug"},openBotOpen=new WorkspaceButton{Text="Open selected client",Glyph="Launch",Enabled=false};
        private readonly WorkspaceButton openBotCancel=new WorkspaceButton{Text="Cancel",Enabled=false};
        private readonly WorkspaceButton openBotCatalog=new WorkspaceButton{Text="OpenRouter",Glyph="Plug"};
        private readonly CheckBox openBotManual=new WorkspaceCheckBox{Text="OpenBot-only proxy",AutoSize=true};
        private readonly TextBox openBotProxy=new TextBox{Dock=DockStyle.Top,MaxLength=512,AccessibleName="OpenBot HTTP proxy URI"};
        private bool restoringOpenBotRoute;
        private string openBotExecutable="";
        private readonly WorkspaceButton openBotBrowse=new WorkspaceButton{Text="Choose OpenBot executable"},openBotDefault=new WorkspaceButton{Text="Use standard OpenBot installation"};
        private readonly Label openBotState=new Label(),openBotDetails=new Label(),openBotClientState=new Label(),openBotCatalogState=new Label();
        private readonly RouteSessionGuard openBotGuard=new RouteSessionGuard(120000),openBotCatalogGuard=new RouteSessionGuard(120000);
        private TableLayoutPanel projectPanel,openBotProjectPanel,openBotActions,clientDiagnostics,clientSummary,openBotDiagnostics,openBotSettings;
        private readonly TextBox openBotFolder=new TextBox{ReadOnly=true};
        private readonly WorkspaceButton openBotProjectBrowse=new WorkspaceButton{Text="Browse"};
        private CancellationTokenSource openBotOperation;
        private bool openBotConnectionCheckInFlight;
        private long openBotInterruptedCheckDue=Int64.MaxValue;
        private RouteProfile openBotRoute,openBotWatchedRoute;
        private CancellationTokenSource openBotHeartbeat;
        private long nextOpenBotHeartbeat;
        private int openBotHeartbeatFailures;
        private const int OpenBotHeartbeatIntervalMilliseconds=60000;
        private string openBotEvidence="Not checked",openBotTone="neutral";
        private bool openBotSelected,openBotRunning,openBotCheckingCatalog;
        private string openBotCatalogTone="neutral",openBotCatalogEvidence="Not checked";
        private long openBotNetworkVerifiedAt=-1;
        private const long OpenBotNetworkReceiptMilliseconds=120000;
        private long nextOpenBotPresence;
        private readonly Stopwatch openBotPresenceClock=Stopwatch.StartNew();
        private readonly WorkspaceButton cancelDetails=new WorkspaceButton{Text="Cancel"};
        private readonly Label readinessSummary=new Label(),homeSession=new Label(),diagnosticStatus=new Label();
        private readonly Label activityOwner=new Label(),activityStep=new Label(),activityElapsed=new Label(),homeActivity=new Label(),homeActivityOwner=new Label(),homeActivityElapsed=new Label();
        private readonly FlowLayoutPanel homeActivityRow=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,WrapContents=true,Visible=false,Margin=new Padding(0)};
        private readonly System.Windows.Forms.Timer activityAnimation=new System.Windows.Forms.Timer{Interval=40};
        private readonly System.Windows.Forms.Timer openBotAnimation=new System.Windows.Forms.Timer{Interval=40};
        private readonly Stopwatch openBotProgressClock=new Stopwatch();
        private readonly WorkspaceProgress openBotProgressBar=NewToolProgress(),openBotDiagnosticBar=NewToolProgress();
        private readonly Label openBotProgressElapsed=new Label(),openBotDiagnosticElapsed=new Label(),openBotMainStep=new Label(),openBotCatalogStep=new Label();
        private FlowLayoutPanel openBotProgressRow,openBotDiagnosticProgressRow;
        private readonly WorkspaceProgress activityProgress=new WorkspaceProgress();
        private readonly WorkspaceButton repairDetails=new WorkspaceButton{Text="Repair and recheck",Glyph="Check"};
        private readonly Stopwatch activityClock=new Stopwatch();
        private string activityClient;
        private bool activityRunning,activityIsCli;
        private long activityLastHeartbeat;
        private readonly WorkspaceButton desktopHome=new WorkspaceButton{Text="Open selected client",Glyph="Launch"},desktopCheck=new WorkspaceButton{Text="Check environment",Glyph="Check"},codexOpen=new WorkspaceButton{Text="Open selected client",Glyph="Launch"},claudeCheck=new WorkspaceButton{Text="Check environment",Glyph="Check"},claudeOpen=new WorkspaceButton{Text="Open selected client",Glyph="Launch"};
        private readonly WorkspaceButton desktopStopMonitoring=new WorkspaceButton{Text="Stop Desktop monitoring",Enabled=false};
        private readonly WorkspaceButton claudeDesktopInventoryButton=new WorkspaceButton{Text="Check environment",Glyph="Check"};
        private readonly Label claudeDesktopInventoryLabel=new Label();
        private readonly WorkspaceButton claudeDesktopOpen=new WorkspaceButton{Text="Open selected client",Glyph="Launch",Enabled=false};
        private string claudeDesktopVerifiedId,claudeDesktopWatchedId;
        private RouteProfile claudeDesktopWatchedRoute;
        private readonly Stopwatch claudeDesktopRefreshClock=Stopwatch.StartNew();
        private long claudeDesktopRefreshDue=Int64.MaxValue;
        private int claudeDesktopRecoveryAttempts;
        private readonly RouteSessionGuard claudeDesktopGuard=new RouteSessionGuard(120000);
        private readonly WorkspaceProgress claudeDesktopClientsBar=NewToolProgress();
        private readonly Stopwatch claudeDesktopProgressClock=new Stopwatch();
        private int claudeDesktopProgressStep;
        private readonly WorkspaceButton claudeDesktopStopMonitoring=new WorkspaceButton{Text="Stop Desktop monitoring",Enabled=false};
        private bool claudeDesktopMonitoringStopped,codexDesktopMonitoringStopped;
        private const string ClaudeCliAccessWarning="claude.ai HTTP 403; API host responded. CLI account/model access unverified.";
        private Task<uint> claudeDesktopActivationPending;
        private CancellationTokenSource claudeDesktopInventoryOperation;
        private string claudeDesktopInventoryEvidence="Installation not checked.";
        private string claudeDesktopTone="neutral";
        private string desktopRegistration,desktopTone="neutral";
        private readonly RouteSessionGuard desktopGuard=new RouteSessionGuard(120000);
        private RouteProfile desktopVerifiedRoute;
        private readonly Stopwatch desktopRefreshClock=Stopwatch.StartNew();
        private long desktopRefreshDue=Int64.MaxValue;
        private CancellationTokenSource desktopRefresh;
        private string desktopLaunchEvidence;
        private readonly Label desktopLaunchState=new Label();
        private string desktopEvidence="Desktop found; connection not verified.";
        private bool desktopRepairSuggested;
        private Task<uint> desktopActivationPending;
        private readonly WorkspaceButton desktopHelp=new WorkspaceButton{Text="Desktop troubleshooting"};
        private readonly WorkspaceButton desktopRepair=new WorkspaceButton{Text="Windows app repair"};
        private readonly WorkspaceButton desktopDetailsCheck=new WorkspaceButton{Text="Check Codex Desktop",Glyph="Check"},desktopDetailsOpen=new WorkspaceButton{Text="Open Codex Desktop",Glyph="Launch"};
        private readonly WorkspaceButton claudeDesktopClientsCheck=new WorkspaceButton{Text="Check Claude Desktop",Glyph="Check"},claudeDesktopClientsOpen=new WorkspaceButton{Text="Open Claude Desktop",Glyph="Launch"};
        private readonly Label claudeDesktopClientsState=new Label();
        private WorkspaceCard openAiActions,anthropicActions;
        private readonly Label desktopStateText=new Label(),codexStateText=new Label(),claudeStateText=new Label();
        private readonly WorkspaceButton missingClientSetup=new WorkspaceButton{Text="Official setup"},repairNow=new WorkspaceButton{Text="Repair and recheck",Glyph="Check"},installClaude=new WorkspaceButton{Text="Install Claude Code",Glyph="Launch"},installClaudeDetails=new WorkspaceButton{Text="Install Claude Code"},claudeSetupDetails=new WorkspaceButton{Text="Official setup"};
        private bool desktopChecking,installingClaude;
        private FlowLayoutPanel desktopDiagnosticActions;
        private readonly Label desktopActionHeading=new Label(),cliActionHeading=new Label();
        private readonly WorkspaceButton cancelGlobal=new WorkspaceButton{Text="Cancel",Size=new Size(148,42),Visible=false};
        private readonly Label desktopHint=new Label();
        private readonly bool offlineMode;
        private bool inventoryRunning,inventoryKnown,inventoryCodex,inventoryClaude,launchPending;
        private int inventoryGeneration,networkNotificationPending;
        private string systemProxyStamp;
        private long nextSystemProxyObservation;
        private DateTime inventoryDue=DateTime.MaxValue;
        private string connectionTone="neutral";
        private sealed class ClientCheck
        {
            internal readonly RouteSessionGuard Guard=new RouteSessionGuard(120000);
            internal RouteProfile Route;
            internal string Exe,Folder,SearchPath,Stage="Ready to check",Status="Check the selected environment to begin.";
            internal bool Auth,Doctor,WebsiteWarning,RepairEligible,DisconnectPending;
            internal string InstallerResult;
            internal int Progress,LaunchGeneration;
            internal long DisconnectRequestedAt;
            internal bool DisconnectWarningShown;
            internal CancellationTokenSource SessionWatch;
            internal string Session="No session started by this launcher.";
            internal void Reset(){Guard.Invalidate();Route=null;Exe=Folder=SearchPath=null;Auth=Doctor=WebsiteWarning=RepairEligible=false;InstallerResult=null;Stage="Connection not verified";Progress=0;Status="Check the selected environment to begin.";}
        }
        private readonly ClientCheck codexState=new ClientCheck(),claudeState=new ClientCheck();
        private readonly DiagnosticRunner.OwnedCliRegistry ownedCli=new DiagnosticRunner.OwnedCliRegistry();
        // Explicit experimental opt-in; production launch remains unchanged.
        private readonly bool managedCliPreview;
        private string managedPendingLaunch;
        private bool refreshingOwnedCliControls;
        private int codexDisconnectGeneration,claudeDisconnectGeneration;
        private int DisconnectGeneration(string client){return client=="codex"?codexDisconnectGeneration:claudeDisconnectGeneration;}
        private readonly Dictionary<DiagnosticRunner.OwnedInteractiveSession,ClientCheck> managedObservations=new Dictionary<DiagnosticRunner.OwnedInteractiveSession,ClientCheck>();
        private readonly WorkspaceButton codexDisconnect=new WorkspaceButton{Text="Stop launcher CLI",Enabled=false},claudeDisconnect=new WorkspaceButton{Text="Stop launcher CLI",Enabled=false};
        private readonly Stopwatch codexRefreshClock=Stopwatch.StartNew();
        private long codexRefreshDue=Int64.MaxValue;
        private bool codexRecoveryPending;
        private int codexRecoveryAttempts;
        private CancellationTokenSource codexRefresh;
        private readonly Stopwatch claudeRefreshClock=Stopwatch.StartNew();
        private long claudeRefreshDue=Int64.MaxValue;
        private bool claudeRecoveryPending;
        private int claudeRecoveryAttempts;
        private CancellationTokenSource claudeRefresh;
        private bool desktopRecoveryPending;
        private int desktopRecoveryAttempts;
        private ClientCheck CurrentCheck {get{return tool.SelectedIndex==1?claudeState:codexState;}}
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
        private readonly Button previewDownload=new WorkspaceButton(), previewApply=new WorkspaceButton(), cancelUpdate=new WorkspaceButton();
        private readonly Label previewDetails=new Label();
        private string uiLanguage="en";
        private bool persistLanguageChoice;
        private readonly string appearancePath;
        private bool translating;
        private readonly Dictionary<Control,string> sourceText=new Dictionary<Control,string>();
        private readonly CheckBox autoRepair=new CheckBox{Text="Automatic Codex repair (official npm; may download)",AutoSize=true,Checked=false};
        private readonly CheckBox autoRepairClaude=new CheckBox{Text="Automatic Claude Code repair (official npm; may download)",AutoSize=true,Checked=false};
        private bool restoringRepair;
        private readonly CheckBox autoUpdates=new CheckBox{Text="Automatic release checks",AutoSize=true,Checked=true};
        internal static bool ResolveManagedCliPreview(bool offline,string environmentValue,bool? explicitOverride)
        {
            return explicitOverride??(!offline&&!String.Equals(environmentValue,"0",StringComparison.Ordinal));
        }
        internal Dashboard() : this(false) { }
        private Dashboard(bool offline,Action<bool> scanOverride=null,Action launchOverride=null,Action desktopOverride=null,Action desktopCheckOverride=null,bool? managedPreviewOverride=null,string testAppearancePath=null)
        {
            offlineMode=offline;
            if(testAppearancePath!=null&&!offline)throw new ArgumentException("Test appearance path requires offline mode.");
            appearancePath=testAppearancePath??AppearancePreferences.DefaultPath();
            queuedCliOverride=scanOverride;queuedDesktopOverride=desktopCheckOverride;
            managedCliPreview=ResolveManagedCliPreview(offline,Environment.GetEnvironmentVariable("VAUMIS_MANAGED_CLI_PREVIEW"),managedPreviewOverride);
            Text = "VDL | " + ReleaseUpdate.Current.ToString(3) + " Preview | " + (BuildIdentity.Source=="local-unverified"?"local":BuildIdentity.Source.Substring(0,8));
            // Load the actual approved mark directly from this assembly, not the shell icon cache.
            using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("VAUMIS.Launcher.ico"))
            {
                if(stream==null)throw new InvalidOperationException("Embedded VDL icon missing.");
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
            var brand=new WorkspaceBrand{Name="LauncherSidebarMark",Size=new Size(44,44),Margin=new Padding(2,0,10,0)};
            var brandRow=new FlowLayoutPanel{Name="VDLBrandRow",AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,34),Tag="sidebar",RightToLeft=RightToLeft.No};
            brandRow.Controls.Add(brand);
            navTitle.Text="VDL";navTitle.Font=CreateWordmarkFont();navTitle.AutoSize=false;navTitle.Size=new Size(94,44);navTitle.TextAlign=ContentAlignment.MiddleLeft;navTitle.Margin=Padding.Empty;navTitle.Tag="wordmark";navTitle.RightToLeft=RightToLeft.No;
            brandRow.Controls.Add(navTitle);nav.Controls.Add(brandRow);
            foreach(string name in new[]{"Home","Connection","Clients","Settings"})
            {
                string pageName=name;
                var b=new WorkspaceButton{Text=name,Glyph=name,Size=new Size(156,42),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,0,0),Tag="nav",Margin=new Padding(2,2,2,2)};
                b.Click+=delegate{ShowPage(pageName);};
                navigation.Add(name,b);nav.Controls.Add(b);
            }
            updateAlert.Text="Update available";updateAlert.Size=new Size(148,42);updateAlert.Tag="primary";updateAlert.Visible=false;updateAlert.Enabled=false;
            updateAlert.Click+=delegate{ShowPage("Settings");ShowSettingsSection("Software updates");};nav.Controls.Add(updateAlert);
            cancelGlobal.Click+=delegate{CancelCurrentCheck();};nav.Controls.Add(cancelGlobal);
            nav.Controls.Add(new Label{Text=ReleaseUpdate.Current.ToString(3)+"  /  Preview",AutoSize=true,Tag="muted",Margin=new Padding(5,24,0,0)});
            shell.Controls.Add(nav,0,0);pageHost.Dock=DockStyle.Fill;shell.Controls.Add(pageHost,1,0);
            tool.DropDownStyle=mode.DropDownStyle=theme.DropDownStyle=ComboBoxStyle.DropDownList;
            tool.Items.AddRange(new object[]{"Codex CLI","Claude Code CLI"});tool.SelectedIndex=0;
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
            var choices=new TableLayoutPanel{ColumnCount=3,RowCount=1,AutoSize=true,Dock=DockStyle.Top,Margin=new Padding(0,0,0,16)};
            for(int col=0;col<3;col++)choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
            foreach(var choice in new[]{chooseCodex,chooseClaude,chooseOpenBot}){choice.Dock=DockStyle.Fill;choice.Height=112;choice.MinimumSize=new Size(0,112);choice.Font=new Font("Segoe UI Semibold",13F);choice.Margin=new Padding(3);choice.AccessibleName=choice.Text+" — "+choice.Provider;}
            choices.Controls.Add(chooseCodex,0,0);choices.Controls.Add(chooseClaude,1,0);choices.Controls.Add(chooseOpenBot,2,0);
            chooseCodex.Click+=delegate{SelectProvider(0);};chooseClaude.Click+=delegate{SelectProvider(1);};chooseOpenBot.Click+=delegate{SelectProvider(2);};
            AddWide(home,choices);
            ConfigureLabel(selectedClient,"Installation not checked.");selectedClient.Tag="muted";
            var projectCard=Card();projectPanel=projectCard;
            var project=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(0),Tag="card"};
            project.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));project.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var pathField=new WorkspacePathField(folder){Dock=DockStyle.Fill,Margin=new Padding(0,0,6,0),Tag="card"};
            browse.AutoSize=false;browse.Height=36;browse.Width=126;browse.Dock=DockStyle.Fill;browse.Margin=new Padding(0);
            project.Controls.Add(pathField,0,0);project.Controls.Add(browse,1,0);
            var routeCombo=(WorkspaceCombo)mode;routeCombo.StyledRoute=true;routeCombo.DisplayText=delegate{return L(mode.Text);};routeCombo.ItemHeight=28;routeCombo.MinimumSize=new Size(0,36);
            AddRow(projectCard,projectCard.RowCount,"Project",project);AddWide(home,projectCard);
            openBotProjectPanel=Card();
            var botProject=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(0),Tag="card"};
            botProject.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));botProject.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var botProjectPath=new WorkspacePathField(openBotFolder){Dock=DockStyle.Fill,Margin=new Padding(0,0,6,0),Tag="card"};
            openBotFolder.AccessibleDescription="Launcher project reference only. Choose the agent workspace in OpenBot.";
            openBotProjectBrowse.AutoSize=false;openBotProjectBrowse.Height=36;openBotProjectBrowse.Width=126;openBotProjectBrowse.Dock=DockStyle.Fill;openBotProjectBrowse.Margin=new Padding(0);
            openBotFolder.Text=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            openBotProjectBrowse.Click+=delegate
            {
                using(var dialog=new FolderBrowserDialog{SelectedPath=openBotFolder.Text})
                    if(dialog.ShowDialog(this)==DialogResult.OK)openBotFolder.Text=dialog.SelectedPath;
            };
            botProject.Controls.Add(botProjectPath,0,0);botProject.Controls.Add(openBotProjectBrowse,1,0);
            AddRow(openBotProjectPanel,openBotProjectPanel.RowCount,"Project",botProject);AddWide(home,openBotProjectPanel);
            ConfigureLabel(routeSummary,"System route");
            ConfigureLabel(status,"Check the selected environment to begin.");status.Font=new Font("Segoe UI Semibold",10F);AddWide(home,status);
            ConfigureLabel(readinessSummary,"Ready to check");readinessSummary.Tag="muted";AddWide(home,readinessSummary);
            ConfigureLabel(homeSession,"");homeSession.Tag="muted";homeSession.Visible=false;AddWide(home,homeSession);
            phase.AutoSize=true;phase.Margin=new Padding(3,2,3,2);phase.Text="Ready to check";phase.Tag="muted";
            ConfigureLabel(homeActivityOwner,"");ConfigureLabel(homeActivity,"");ConfigureLabel(homeActivityElapsed,"00:00");
            homeActivityOwner.Tag=homeActivity.Tag=homeActivityElapsed.Tag="muted";
            homeActivityOwner.RightToLeft=homeActivityElapsed.RightToLeft=RightToLeft.No;
            homeActivityRow.Controls.Add(homeActivityOwner);homeActivityRow.Controls.Add(homeActivity);homeActivityRow.Controls.Add(homeActivityElapsed);
            progress.Minimum=0;progress.Maximum=6;progress.Value=0;progress.Height=12;progress.MinimumSize=new Size(0,12);progress.Dock=DockStyle.Top;progress.AccessibleName="Connection check progress";
            ConfigureLabel(sessionStatus,"No session started by this launcher.");sessionStatus.Tag="muted";
            daily.Text="Check environment";((WorkspaceButton)daily).Glyph="Check";daily.Tag="secondary";
            openAiActions=ToolGroup(4,managedCliPreview);
            AddToolRow(openAiActions,0,"Codex Desktop",desktopCheck,desktopHome,managedCliPreview?desktopStopMonitoring:null);
            AddToolState(openAiActions,1,desktopStateText);
            AddToolRow(openAiActions,2,"Codex CLI",daily,codexOpen,managedCliPreview?codexDisconnect:null);
            AddToolState(openAiActions,3,codexStateText);
            desktopStopMonitoring.Click+=delegate{if(!RemoveQueuedCheck(CheckTarget.CodexDesktop))StopDesktopMonitoring();};
            AddWide(home,openAiActions);
            anthropicActions=ToolGroup(4,managedCliPreview);
            AddToolRow(anthropicActions,0,"Claude Desktop",claudeDesktopInventoryButton,claudeDesktopOpen,managedCliPreview?claudeDesktopStopMonitoring:null);
            AddToolState(anthropicActions,1,claudeDesktopInventoryLabel);
            AddToolRow(anthropicActions,2,"Claude Code CLI",claudeCheck,claudeOpen,managedCliPreview?claudeDisconnect:null);
            AddToolState(anthropicActions,3,claudeStateText);
            codexDisconnect.Click+=delegate{if(!RemoveQueuedCheck(CheckTarget.CodexCli))DisconnectOwnedCli("codex");};
            claudeDisconnect.Click+=delegate{if(!RemoveQueuedCheck(CheckTarget.ClaudeCli))DisconnectOwnedCli("claude");};
            AddWide(home,anthropicActions);
            openBotActions=ToolGroup(2,managedCliPreview);
            AddToolRow(openBotActions,0,"OpenBot",openBotCheck,openBotOpen,managedCliPreview?openBotCancel:null);
            AddToolState(openBotActions,1,openBotState);
            AddWide(home,openBotActions);
            // One shared bottom slot for legacy checks; the OpenBot slot is independent.
            AddWide(home,homeActivityRow);AddWide(home,progress);
            openBotProgressRow=AddOpenBotProgress(home,openBotProgressBar,openBotMainStep,openBotProgressElapsed,"OpenBot");
            openBotBrowse.Click+=delegate
            {
                using(var dialog=new OpenFileDialog{Title=L("Choose OpenBot executable"),Filter="Windows executable (*.exe)|*.exe",CheckFileExists=true,RestoreDirectory=true})
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    try{openBotExecutable=OpenBotDesktop.SelectExecutable(dialog.FileName);OpenBotRouteEdited();}
                    catch(ArgumentException){Write("[openbot] Select a local OpenBot executable.");}
                }
            };
            openBotDefault.Click+=delegate{openBotExecutable="";OpenBotRouteEdited();};
            openBotManual.CheckedChanged+=delegate{OpenBotRouteEdited();};
            openBotProxy.TextChanged+=delegate{OpenBotRouteEdited();};
            openBotCatalog.Click+=delegate{CheckOpenBot(false,true);};
            openBotCheck.Click+=delegate{CheckOpenBot(false);};
            openBotCancel.Click+=delegate
            {
                if(openBotInterruptedCheckDue!=Int64.MaxValue)
                {
                    ResetOpenBot();RenderWorkspaceState();
                    Write("[openbot] Deferred connection check cancelled by user; no app process terminated.");
                }
                else if(openBotOperation!=null&&!openBotCheckingCatalog)CheckOpenBot(false);
                else if(openBotOperation==null&&openBotWatchedRoute!=null)
                {
                    ResetOpenBot();RenderWorkspaceState();
                    Write("[openbot] Monitoring stopped by user; no app process terminated.");
                }
            };
            openBotOpen.Click+=delegate{CheckOpenBot(true);};
            claudeDesktopStopMonitoring.Click+=delegate{if(!RemoveQueuedCheck(CheckTarget.ClaudeDesktop))StopClaudeDesktopMonitoring();};
            claudeDesktopOpen.Click+=delegate{OpenClaudeDesktop();};
            claudeDesktopInventoryButton.Click+=delegate{RequestConnection(CheckTarget.ClaudeDesktop);};
            claudeDesktopClientsCheck.Click+=delegate{RequestConnection(CheckTarget.ClaudeDesktop);};
            claudeDesktopClientsOpen.Click+=delegate{OpenClaudeDesktop();};
            missingClientSetup.Click+=delegate{OpenSetup(tool.SelectedIndex==1?"claude":"codex");};missingClientSetup.Visible=false;repairNow.Visible=false;repairNow.Click+=delegate{RequestRepair();};installClaude.Visible=false;installClaude.Click+=delegate{InstallMissingClaude();};AddWide(home,Actions(repairNow,installClaude,missingClientSetup));
            desktopCheck.Click+=delegate{RequestConnection(CheckTarget.CodexDesktop);};
            claudeCheck.Click+=delegate{RequestConnection(CheckTarget.ClaudeCli);};
            codexOpen.Click+=delegate{if(codexOpen.Enabled)OpenClientFromHome(0,scanOverride,launchOverride);};
            claudeOpen.Click+=delegate{if(claudeOpen.Enabled)OpenClientFromHome(1,scanOverride,launchOverride);};
            desktopHome.Click+=delegate{if(!DesktopCanOpen())return;if(desktopOverride!=null)desktopOverride();else OpenDesktop(true);};
            ConfigureLabel(desktopHint,"Desktop uses its own network settings. CLI checks are separate.");desktopHint.Tag="muted";AddWide(home,desktopHint);
            cancel.Dock=DockStyle.Top;cancel.Visible=false;cancel.Margin=new Padding(3,2,3,4);AddWide(home,cancel);
            var routes=NewPage("Connection","Connection","");
            openBotDiagnostics=Card();AddTitle(openBotDiagnostics,"OpenBot");
            ConfigureLabel(openBotDetails,"Not checked");AddWide(openBotDiagnostics,openBotDetails);
            var botHome=new WorkspaceButton{Text="Home"};botHome.Click+=delegate{ShowPage("Home");};
            var botSettings=new WorkspaceButton{Text="Settings",Glyph="Settings"};
            botSettings.Click+=delegate{ShowPage("Settings");ShowSettingsSection("Connection");};
            AddWide(openBotDiagnostics,Actions(openBotCatalog,botSettings,botHome));
            ConfigureLabel(openBotCatalogState,"OpenRouter • Not checked");AddWide(openBotDiagnostics,openBotCatalogState);
            openBotDiagnosticProgressRow=AddOpenBotProgress(openBotDiagnostics,openBotDiagnosticBar,openBotCatalogStep,openBotDiagnosticElapsed,"OpenRouter");
            AddWide(routes,openBotDiagnostics);
            var live=Card();clientDiagnostics=live;AddTitle(live,"Live diagnostic activity");
            ConfigureLabel(activityOwner,"Not checked");activityOwner.Font=new Font("Segoe UI Semibold",11F);
            ConfigureLabel(activityElapsed,"00:00");activityElapsed.Tag="muted";
            var activityHeader=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Top,WrapContents=false};activityHeader.Controls.Add(activityOwner);activityHeader.Controls.Add(activityElapsed);AddWide(live,activityHeader);
            ConfigureLabel(activityStep,"Ready to check");AddWide(live,activityStep);
            activityProgress.Minimum=0;activityProgress.Maximum=6;activityProgress.Height=12;activityProgress.MinimumSize=new Size(0,12);activityProgress.Dock=DockStyle.Top;activityProgress.Visible=false;activityProgress.AccessibleName="Connection check progress";AddWide(live,activityProgress);
            var summaryCard=Card();clientSummary=summaryCard;AddTitle(summaryCard,"Connection summary");AddWide(summaryCard,selectedClient);AddWide(summaryCard,routeSummary);AddWide(summaryCard,phase);AddWide(summaryCard,sessionStatus);
            ConfigureLabel(diagnosticStatus,"Check the selected environment to begin.");AddWide(summaryCard,diagnosticStatus);
            var routeSettingsLink=new WorkspaceButton{Text="Settings",Glyph="Settings"};
            routeSettingsLink.Click+=delegate{ShowPage("Settings");ShowSettingsSection("Connection");};AddWide(summaryCard,Actions(routeSettingsLink));
            cancelDetails.Click+=delegate{CancelCurrentCheck();};cancelDetails.Visible=false;
            repairDetails.Click+=delegate{RequestRepair();};repairDetails.Visible=false;
            desktopDetailsCheck.Click+=delegate{RequestConnection(CheckTarget.CodexDesktop);};desktopDetailsOpen.Click+=delegate{if(!DesktopCanOpen())return;if(desktopOverride!=null)desktopOverride();else OpenDesktop(true);};
            desktopRepair.Visible=false;desktopRepair.Click+=delegate{OpenDesktopRepair();};
            desktopHelp.Click+=delegate{try{Process.Start(new ProcessStartInfo("https://help.openai.com/en/articles/9247338-network-recommendations-for-chatgpt-errors-on-web-and-apps"){UseShellExecute=true});}catch(Exception){Write("[desktop] Could not open official network troubleshooting.");}};
            ConfigureLabel(desktopActionHeading,"Codex Desktop");desktopActionHeading.Font=new Font("Segoe UI Semibold",10F);AddWide(live,desktopActionHeading);
            desktopDiagnosticActions=Actions(desktopDetailsCheck,desktopDetailsOpen,desktopRepair,desktopHelp);AddWide(live,desktopDiagnosticActions);
            ConfigureLabel(desktopLaunchState,"");desktopLaunchState.Tag="muted";AddWide(live,desktopLaunchState);desktopLaunchState.Visible=false;
            installClaudeDetails.Visible=false;installClaudeDetails.Click+=delegate{InstallMissingClaude();};
            claudeSetupDetails.Visible=false;claudeSetupDetails.Click+=delegate{OpenSetup("claude");};
            ConfigureLabel(cliActionHeading,"Codex CLI");cliActionHeading.Font=new Font("Segoe UI Semibold",10F);AddWide(live,cliActionHeading);
            AddWide(live,Actions(scan,launch,repairDetails,installClaudeDetails,claudeSetupDetails,cancelDetails));AddWide(routes,live);
            var details=Card();AddTitle(details,"Diagnostic details");
            log.Multiline=true;log.ReadOnly=true;log.Dock=DockStyle.Fill;log.Margin=new Padding(0);log.Font=new Font("Consolas",10F);log.AccessibleName="Sanitized diagnostic activity";
            var logViewport=new TableLayoutPanel{ColumnCount=2,RowCount=1,Height=280,AutoSize=false,Dock=DockStyle.Top,Margin=new Padding(3),RightToLeft=RightToLeft.No,Tag="card"};
            logViewport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));logViewport.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,SystemInformation.VerticalScrollBarWidth));
            logViewport.RowStyles.Add(new RowStyle(SizeType.Percent,100));logRail.Dock=DockStyle.Fill;logRail.Margin=new Padding(0);
            logViewport.Controls.Add(log,0,0);logViewport.Controls.Add(logRail,1,0);AddWide(details,logViewport);
            log.ScrollPositionChanged+=SyncLogRail;logRail.ScrollRequested+=log.SetScrollOffset;
            log.HandleCreated+=delegate{SyncLogRail();};log.VisibleChanged+=delegate{if(log.Visible)SyncLogRail();};
            var homeLink=new WorkspaceButton{Text="Home"};homeLink.Click+=delegate{ShowPage("Home");};
            var copyReport=new WorkspaceButton{Text="Copy diagnostic report"};
            copyReport.Click+=delegate{try{if(log.TextLength>0){Clipboard.SetText(log.Text);copyReport.Text="Report copied";}}catch(System.Runtime.InteropServices.ExternalException){copyReport.Text="Copy unavailable";}};
            log.TextChanged+=delegate{copyReport.Enabled=log.TextLength>0;if(sourceText.ContainsKey(copyReport)&&sourceText[copyReport]!="Copy diagnostic report")copyReport.Text="Copy diagnostic report";};copyReport.Enabled=false;
            var saveReport=new WorkspaceButton{Text="Save diagnostic report"};saveReport.Enabled=false;
            log.TextChanged+=delegate{saveReport.Enabled=log.TextLength>0;};
            saveReport.Click+=delegate{using(var dialog=new SaveFileDialog{Filter="Text report (*.txt)|*.txt",FileName="VDL-diagnostics.txt",OverwritePrompt=true}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;try{File.WriteAllText(dialog.FileName,log.Text,System.Text.Encoding.UTF8);saveReport.Text="Report saved";}catch(IOException){saveReport.Text="Could not save report";}catch(UnauthorizedAccessException){saveReport.Text="Could not save report";}}};
            AddWide(details,Actions(copyReport,saveReport,homeLink));AddWide(routes,details);AddWide(routes,summaryCard);

            var clients=NewPage("Clients","Development clients","Local installation is separate from sign-in and service access.");
            var codex=Card();AddTitle(codex,"Codex CLI");ConfigureLabel(codexCard,"Installation not checked.");AddWide(codex,codexCard);
            var useCodex=new WorkspaceButton{Text="Select Codex"};useCodex.Click+=delegate{if(CanSwitchProvider()){SelectProvider(0);ShowPage("Home");}};
            var codexGuide=new WorkspaceButton{Text="Official setup"};codexGuide.Click+=delegate{OpenSetup("codex");};AddWide(codex,Actions(useCodex,codexGuide,desktop));AddWide(clients,codex);
            var claudeDesktopCard=Card();AddTitle(claudeDesktopCard,"Claude Desktop");
            ConfigureLabel(claudeDesktopClientsState,"Installation not checked.");AddWide(claudeDesktopCard,claudeDesktopClientsState);
            AddWide(claudeDesktopCard,Actions(claudeDesktopClientsCheck,claudeDesktopClientsOpen));AddWide(claudeDesktopCard,claudeDesktopClientsBar);AddWide(clients,claudeDesktopCard);
            var claude=Card();AddTitle(claude,"Claude Code CLI");ConfigureLabel(claudeCard,"Installation not checked.");AddWide(claude,claudeCard);
            var useClaude=new WorkspaceButton{Text="Select Claude Code CLI"};useClaude.Click+=delegate{if(CanSwitchProvider()){SelectProvider(1);ShowPage("Home");}};
            var claudeGuide=new WorkspaceButton{Text="Official setup"};claudeGuide.Click+=delegate{OpenSetup("claude");};AddWide(claude,Actions(useClaude,claudeGuide));AddWide(clients,claude);
            var botCard=Card();AddTitle(botCard,"OpenBot");ConfigureLabel(openBotClientState,"Not checked");AddWide(botCard,openBotClientState);
            var useOpenBot=new WorkspaceButton{Text="Select this tool"};useOpenBot.Click+=delegate{if(CanSwitchProvider()){SelectProvider(2);ShowPage("Home");}};
            var botSetup=new WorkspaceButton{Text="Official setup"};
            botSetup.Click+=delegate{try{Process.Start(new ProcessStartInfo("https://openbot.run/download"){UseShellExecute=true});}catch(Exception){Write("[openbot] Could not open the official download page.");}};
            AddWide(botCard,Actions(useOpenBot,botSetup));AddWide(clients,botCard);
            refreshClients.Text="Refresh local inventory";refreshClients.Click+=delegate{RequestInventory();};AddWide(clients,Actions(refreshClients));
            var settings=NewPage("Settings","Settings","Personalize the workspace. Preferences are saved only on request.");
            var tabButtons=new List<Button>();
            foreach(string key in new[]{"Appearance","Connection","Software updates","Privacy and diagnostics","Install preview"})
            {
                string section=key;
                var tab=new WorkspaceButton{Text=key,Tag="nav",TextAlign=ContentAlignment.MiddleCenter};
                tab.Click+=delegate{ShowSettingsSection(section);};settingsTabs.Add(section,tab);tabButtons.Add(tab);
            }
            AddWide(settings,Actions(tabButtons.ToArray()));
            var routeCard=Card();AddTitle(routeCard,"Connection");
            // The native ComboBox preferred size is shorter than its rounded face.
            // Each field therefore owns a full-height row independent of hint wrapping.
            var routeFieldRow=SettingsRouteRow("Route",mode);AddWide(routeCard,routeFieldRow);
            var proxyField=new WorkspacePathField(proxy){Dock=DockStyle.Fill,Tag="card"};
            proxyRouteRow=SettingsRouteRow("HTTP proxy",proxyField);AddWide(routeCard,proxyRouteRow);
            ConfigureLabel(routeHint,"System: follows the configured Windows route.");routeHint.Tag="muted";routeHint.Margin=new Padding(3,7,3,5);AddWide(routeCard,routeHint);
            AddWide(routeCard,Actions(save,forget));AddWide(settings,routeCard);
            openBotSettings=Card();AddTitle(openBotSettings,"OpenBot");AddTitle(openBotSettings,"Advanced settings");
            AddWide(openBotSettings,openBotManual);
            AddWide(openBotSettings,openBotProxy);
            var saveBot=new WorkspaceButton{Text="Save preferences"};
            saveBot.Click+=delegate
            {
                try
                {
                    SaveOpenBotPreferences();
                    Write("[openbot] Preferences saved locally; the running app was not changed.");
                    MessageBox.Show(this,L("Preferences saved."),L("Settings"));
                }
                catch(Exception){MessageBox.Show(this,L("Could not save preferences."),L("Settings"));}
            };
            AddWide(openBotSettings,Actions(openBotBrowse,openBotDefault));AddWide(openBotSettings,Actions(saveBot));
            AddWide(settings,openBotSettings);
            var appearance=Card();AddTitle(appearance,"Appearance");AddRow(appearance,1,"Theme",theme);
            language.DropDownStyle=ComboBoxStyle.DropDownList;language.Items.AddRange(UiLanguage.LanguageNames());language.SelectedIndex=0;
            AddRow(appearance,2,"Language",language);AddWide(settings,appearance);
            var styledTheme=(WorkspaceCombo)theme;styledTheme.StyledRoute=true;styledTheme.DisplayText=delegate{return L(theme.Text);};styledTheme.MinimumSize=new Size(0,36);
            var styledLanguage=(WorkspaceCombo)language;styledLanguage.StyledRoute=true;styledLanguage.MinimumSize=new Size(0,36);
            var releaseCard=Card();AddTitle(releaseCard,"Software updates");AddTitle(releaseCard,"Installed version "+ReleaseUpdate.Current.ToString(3));
            ConfigureLabel(updateStatus,"Update status not checked.");updateStatus.Font=new Font("Segoe UI Semibold",11F);AddWide(releaseCard,updateStatus);
            ConfigureLabel(updateCheckDetail,"");updateCheckDetail.Tag="muted";AddWide(releaseCard,updateCheckDetail);
            updateButton.Text="Update";updateButton.Tag="primary";updateButton.Click+=delegate{InstallAvailableUpdate();};
            checkUpdate.Text="Check now";checkUpdate.Click+=delegate{CheckUpdates();};
            storeUpdate.Text="Open Store updates";storeUpdate.Click+=delegate{OpenStoreUpdates();};
            var releasePage=new WorkspaceButton{Text="Release notes"};releasePage.Click+=delegate{OpenProjectPage();};
            var evidencePage=new WorkspaceButton{Text="Build verification"};evidencePage.Click+=delegate{OpenPreviewEvidence();};
            previewDownload.Text="Download preview";previewDownload.Click+=delegate{OpenPreviewDownload();};
            previewApply.Text="Install preview";previewApply.Click+=delegate{InstallDownloadedPreview();};
            ConfigureLabel(previewDetails,"");
            cancelUpdate.Text="Cancel";cancelUpdate.Click+=delegate{var operation=updateCheck??(updating?active:null);if(operation!=null){operation.Cancel();cancelUpdate.Enabled=false;}};
            AddWide(releaseCard,Actions(checkUpdate,previewDownload,updateButton,cancelUpdate,storeUpdate));AddWide(releaseCard,Actions(previewApply));AddWide(releaseCard,previewDetails);AddWide(releaseCard,Actions(evidencePage,releasePage));AddWide(releaseCard,autoUpdates);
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
            AddWide(preferences,Actions(saveAppearance));AddWide(settings,preferences);
            settingsSections.Add("Appearance",new Control[]{appearance,preferences});settingsSections.Add("Connection",new Control[]{routeCard,openBotSettings});settingsSections.Add("Software updates",new Control[]{releaseCard});settingsSections.Add("Privacy and diagnostics",new Control[]{ready});settingsSections.Add("Install preview",new Control[]{install});
            RegisterText(this);
            status.TextChanged+=delegate{if(!translating){string value;if(sourceText.TryGetValue(status,out value)){CurrentCheck.Status=value;diagnosticStatus.Text=value;}}};
            sessionStatus.TextChanged+=delegate{if(!translating){string value;if(sourceText.TryGetValue(sessionStatus,out value)){CurrentCheck.Session=value;RenderWorkspaceState();}}};
            ShowSettingsSection("Appearance");
            language.SelectedIndexChanged+=delegate
            {
                SetLanguage(UiLanguage.CodeAt(language.SelectedIndex));
                if(!persistLanguageChoice)return;
                try{AppearancePreferences.SaveLanguage(appearancePath,uiLanguage,theme.Text,autoUpdates.Checked);}
                catch(Exception){MessageBox.Show(this,L("Could not save preferences."),L("Settings"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            };
            autoUpdates.CheckedChanged+=delegate{nextAutomaticCheck=autoUpdates.Checked?DateTime.UtcNow.AddSeconds(3):DateTime.MaxValue;};
            ShowPage("Home");RenderUpdate();
            tool.AccessibleName = "AI development client"; mode.AccessibleName = "Network route";
            folder.AccessibleName = "Project directory"; theme.AccessibleName = "Color theme";
            launch.Enabled = cancel.Enabled = false;desktop.Enabled=false;
            scan.Click += delegate { RequestConnection(SelectedCheck); }; daily.Click += delegate { RequestConnection(CheckTarget.CodexCli); };
            save.Click += delegate { SavePreferences(); }; forget.Click += delegate { ForgetPreferences(); }; cancel.Click += delegate { CancelCurrentCheck(); };
            launch.Click += delegate { if(!CanOpenCli(CurrentCheck))return;if(launchOverride!=null)launchOverride();else Launch(); };
            desktop.Click += delegate { OpenDesktop(false); };
            browse.Click += delegate { using (var d = new FolderBrowserDialog()) { if (d.ShowDialog(this) == DialogResult.OK) folder.Text = d.SelectedPath; } };
            tool.SelectedIndexChanged += delegate { progress.Value=CurrentCheck.Progress;progress.Invalidate();phase.Text=CurrentCheck.Stage;status.Text=CurrentCheck.Status;sessionStatus.Text=CurrentCheck.Session;routeSummary.Text=mode.Text+" route • "+(guard.IsFresh()?"Checks completed":"Not verified");RefreshClients();RenderUpdate(); };
            mode.SelectedIndexChanged += delegate { proxy.Enabled = mode.Text == "Manual"; Invalidate("Route changed."); ResetUpdate(); };
            proxy.TextChanged += delegate { Invalidate("Proxy changed."); ResetUpdate(); }; folder.TextChanged += delegate { Invalidate("Project changed.",!updating);RequestInventory(); };
            theme.SelectedIndexChanged += delegate { ApplyTheme(this, theme.Text == "Dark"); ApplyTitleBar(); };
            ApplyTheme(this, true);
            activityAnimation.Tick+=delegate{if(activityRunning&&!closing&&activityProgress.Indeterminate){activityProgress.AnimationMilliseconds=progress.AnimationMilliseconds=activityClock.ElapsedMilliseconds;activityProgress.Invalidate();progress.Invalidate();}};
            openBotAnimation.Tick+=delegate{if(!closing&&openBotOperation!=null)UpdateOpenBotProgressFrame();};
            timer.Interval = 1000;
            timer.Tick += delegate
            {
                if(ObserveSystemProxyChange())return;
                ObserveOpenBotProcess();
                if(connectionQueue.Count==0&&!ConnectionWorkerBusy()&&!ResumeInterruptedOpenBotCheck())MaintainOpenBotReadiness();
                if(openBotRoute!=null&&!openBotGuard.IsFresh())
                {
                    // Expired preflight evidence is not a disconnect or a stopped desktop client.
                    // Expiring a Home receipt cannot cancel an independent catalog probe.
                    openBotRoute=null;openBotNetworkVerifiedAt=-1;openBotTone="neutral";openBotEvidence="Not checked";
                    RenderWorkspaceState();
                }
                if(openBotNetworkVerifiedAt>=0&&!OpenBotNetworkReceiptFresh(openBotNetworkVerifiedAt,openBotPresenceClock.ElapsedMilliseconds))
                {openBotNetworkVerifiedAt=-1;if(openBotSelected)RenderWorkspaceState();}
                if(openBotCatalogTone=="success"&&!openBotCatalogGuard.IsFresh())
                {openBotCatalogTone="neutral";openBotCatalogEvidence="Not checked";if(openBotSelected)RenderWorkspaceState();}
                if(activityRunning)RenderActivityClock();
                if(desktopActivationPending!=null&&desktopActivationPending.IsCompleted&&!desktopChecking){GC.KeepAlive(desktopActivationPending.Exception);desktopActivationPending=null;RenderUpdate();}
                if(!inventoryRunning&&DateTime.UtcNow>=inventoryDue)RunInventory();
                if(claudeDesktopActivationPending!=null&&claudeDesktopActivationPending.IsCompleted&&claudeDesktopInventoryOperation==null){GC.KeepAlive(claudeDesktopActivationPending.Exception);claudeDesktopActivationPending=null;RenderUpdate();}
                RefreshOwnedCliControls();
                DrainConnectionQueue(); if(connectionQueue.Count==0&&!ConnectionWorkerBusy())MaintainCodexReadiness();
                if(connectionQueue.Count==0&&!ConnectionWorkerBusy())MaintainClaudeReadiness();
                if(CanRecoverExpiredClaude())
                {
                    claudeState.Stage="Connection not verified";claudeState.Status="Connection not verified";
                }
                bool expired=false;foreach(var state in new[]{codexState,claudeState})if(state.Route!=null&&!state.Guard.IsFresh()&&
                    !(state==codexState&&(codexRefresh!=null||codexRecoveryPending||codexRecoveryAttempts>=RouteSessionGuard.MaxAutomaticRecoveryAttempts||CanRecoverExpiredCodex()))&&
                    !(state==claudeState&&(claudeRefresh!=null||claudeRecoveryPending||claudeRecoveryAttempts>=RouteSessionGuard.MaxAutomaticRecoveryAttempts||CanRecoverExpiredClaude())))
                    {state.Reset();state.Status="Launch verification expired; existing sessions are unaffected.";expired=true;}
                if((codexRefresh!=null||codexRecoveryPending||CanRecoverExpiredCodex()||claudeRefresh!=null||claudeRecoveryPending||CanRecoverExpiredClaude())&&
                    ((codexState.Route!=null&&!codexState.Guard.IsFresh())||(claudeState.Route!=null&&!claudeState.Guard.IsFresh())))RenderUpdate();
                if(expired){progress.Value=CurrentCheck.Progress;phase.Text=CurrentCheck.Stage;status.Text=CurrentCheck.Status;routeSummary.Text=mode.Text+" route • "+(guard.IsFresh()?"Checks completed":"Not verified");RefreshClients();RenderUpdate();}
                if(claudeDesktopInventoryOperation==null&&claudeDesktopTone=="success"&&!claudeDesktopGuard.IsFresh()){claudeDesktopVerifiedId=null;claudeDesktopTone="neutral";claudeDesktopInventoryEvidence="Desktop verification expired or unavailable.";RenderUpdate();}
                if(connectionQueue.Count==0&&!ConnectionWorkerBusy())MaintainDesktopReadiness();
                if(connectionQueue.Count==0&&!ConnectionWorkerBusy())MaintainClaudeDesktopReadiness();
                if(updates.Expire())RenderUpdate();
                if(previewNotice!=null&&!PreviewFresh()){previewNotice=null;previewSummary="Update status not checked.";RenderUpdate();}
                if(autoUpdates.Checked&&!closing&&connectionQueue.Count==0&&!ConnectionWorkerBusy()&&packageChannel==PackageChannel.Standalone&&DateTime.UtcNow>=nextAutomaticCheck)
                { nextAutomaticCheck=DateTime.MaxValue; CheckUpdates(); }
            };
            if (!offline)
            {
                RestorePreferences();
                persistLanguageChoice=true;
                RestoreOpenBotRoute();
                RestoreRepairConsent();
                autoRepair.CheckedChanged+=delegate{if(!restoringRepair)SaveRepairConsent("codex",autoRepair);};
                autoRepairClaude.CheckedChanged+=delegate{if(!restoringRepair)SaveRepairConsent("claude",autoRepairClaude);};
                RefreshClients();
                Shown+=delegate{RequestInventory();if(!automaticChecked){automaticChecked=true;nextAutomaticCheck=DateTime.UtcNow.AddSeconds(15);}};
                timer.Start();
                NetworkChange.NetworkAddressChanged += NetworkChanged;
                SystemEvents.PowerModeChanged += PowerChanged;
            }
            else if(testAppearancePath!=null)
            {
                RestoreAppearance();
                persistLanguageChoice=true;
            }
            FormClosing += delegate(object sender,FormClosingEventArgs e) {
                if(managedCliPreview&&e.CloseReason==CloseReason.UserClosing&&MayHaveOwnedCliProcesses()&&MessageBox.Show(this,L("Exit active work in the official clients first. Closing the launcher will stop remaining launcher-owned CLI processes."),L("Disconnect"),MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK){e.Cancel=true;return;}
                closing = true; ResetOpenBot(); connectionQueue.Clear(); if(claudeDesktopInventoryOperation!=null)claudeDesktopInventoryOperation.Cancel(); StopCodexRefresh();StopClaudeRefresh(); desktopGuard.Invalidate();StopDesktopRefresh(); codexState.Guard.Invalidate();claudeState.Guard.Invalidate(); if (active != null) active.Cancel(); if(updateCheck!=null)updateCheck.Cancel(); foreach(var state in new[]{codexState,claudeState})if(state.SessionWatch!=null)state.SessionWatch.Cancel(); timer.Stop();activityAnimation.Stop();openBotAnimation.Stop(); ownedCli.Dispose();managedObservations.Clear(); };
            Disposed += delegate
            {
                ResetOpenBot();if (!offline) { NetworkChange.NetworkAddressChanged -= NetworkChanged; SystemEvents.PowerModeChanged -= PowerChanged; }
                if(claudeDesktopInventoryOperation!=null)claudeDesktopInventoryOperation.Cancel();
                ownedCli.Dispose();timer.Dispose();activityAnimation.Dispose();openBotAnimation.Dispose();
                if(smallWindowIcon!=null)smallWindowIcon.Dispose();if(largeWindowIcon!=null)largeWindowIcon.Dispose();
            };
        }
        private static Font CreateWordmarkFont()
        {
            // Windows 10/11 geometric variable typeface; retain a local fallback.
            var font=new Font("Bahnschrift SemiBold",23F,FontStyle.Regular);
            if(font.FontFamily.Name.StartsWith("Bahnschrift",StringComparison.OrdinalIgnoreCase))return font;
            font.Dispose();return new Font("Segoe UI Semibold",23F,FontStyle.Regular);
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
                chooseCodex.RightToLeft=chooseClaude.RightToLeft=chooseOpenBot.RightToLeft=rtl?RightToLeft.Yes:RightToLeft.No;
                foreach(var combo in new[]{(WorkspaceCombo)mode,(WorkspaceCombo)theme,(WorkspaceCombo)language}){combo.DisplayRtl=rtl;combo.Invalidate();}tool.Invalidate();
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
                foreach(var group in settingsSections)foreach(Control card in group.Value)card.Visible=group.Key==settingsSection&&(card!=openBotSettings||openBotSelected);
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
        private static WorkspaceProgress NewToolProgress()
        {return new WorkspaceProgress{Height=12,MinimumSize=new Size(0,12),Dock=DockStyle.Top,Visible=false};}
        private static FlowLayoutPanel AddOpenBotProgress(TableLayoutPanel panel,WorkspaceProgress bar,Label step,Label elapsed,string name)
        {
            var row=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,WrapContents=true,Visible=false,Margin=new Padding(0)};
            var owner=new Label();ConfigureLabel(owner,name);
            ConfigureLabel(step,"Checking environment");
            ConfigureLabel(elapsed,"00:00");
            owner.Tag=step.Tag=elapsed.Tag="muted";
            owner.RightToLeft=elapsed.RightToLeft=RightToLeft.No;
            row.Controls.Add(owner);row.Controls.Add(step);row.Controls.Add(elapsed);AddWide(panel,row);
            bar.Minimum=0;bar.Maximum=(int)OpenBotCheckStep.Complete;bar.Indeterminate=false;
            bar.AccessibleName="Connection check progress";AddWide(panel,bar);
            return row;
        }
        private void UpdateOpenBotProgressFrame()
        {
            string elapsed=openBotProgressClock.Elapsed.ToString(@"mm\:ss",System.Globalization.CultureInfo.InvariantCulture);
            if(openBotProgressElapsed.Text!=elapsed)openBotProgressElapsed.Text=elapsed;
            if(openBotDiagnosticElapsed.Text!=elapsed)openBotDiagnosticElapsed.Text=elapsed;

        }

        private void ShowOpenBotCheckStep(bool catalog,OpenBotCheckStep stage,bool reset=false)
        {
            var bar=catalog?openBotDiagnosticBar:openBotProgressBar;
            var label=catalog?openBotCatalogStep:openBotMainStep;
            int value=(int)stage;
            if(!reset&&value<bar.Value)return;
            bar.Value=value;bar.Indeterminate=false;
            string caption;
            switch(stage)
            {
                case OpenBotCheckStep.VerifyPublisher: caption="Checking Windows package health";break;
                case OpenBotCheckStep.SelectRoute: caption="Check selected network route";break;
                case OpenBotCheckStep.CheckProxy: caption="Checking Windows network access"; break;
                case OpenBotCheckStep.ProbeNetwork: caption= catalog?"Check OpenRouter HTTPS":"Checking Windows network access";break;
                case OpenBotCheckStep.ConfirmRoute: caption="Check selected network route";break;
                case OpenBotCheckStep.Complete: caption="Readiness checks passed";break;
                default: caption="Checking environment";break;
            }
            label.Text=caption;
            bar.Invalidate();
        }

        private void SyncHomeProgress()
        {
            // Use the same Home slot for every foreground operation. If a Claude
            // Desktop check overlaps a CLI operation, the existing foreground
            // operation has priority here; Desktop remains visible on Clients.
            bool desktopBusy=claudeDesktopInventoryOperation!=null;
            var bar=claudeDesktopClientsBar;
            bar.Visible=desktopBusy;
            if(desktopBusy)
            {
                bar.AccessibleName=L("Claude Desktop")+" • "+L("Connection check progress");
                bar.AccessibleDescription=L(claudeDesktopInventoryEvidence);
                bar.Maximum=6;bar.Value=Math.Max(0,claudeDesktopProgressStep);bar.Indeterminate=claudeDesktopProgressStep<0;bar.AnimationMilliseconds=claudeDesktopProgressClock.ElapsedMilliseconds;bar.Invalidate();
            }
            progress.Visible=homeActivityRow.Visible=activityRunning||desktopBusy;
            if(!activityRunning&&desktopBusy)
            {
                var elapsed=claudeDesktopProgressClock.Elapsed;
                string duration=((int)elapsed.TotalMinutes).ToString("00")+":"+elapsed.Seconds.ToString("00");
                string prior;if(!sourceText.TryGetValue(homeActivity,out prior)||prior!=claudeDesktopInventoryEvidence)homeActivity.Text=claudeDesktopInventoryEvidence;
                if(!sourceText.TryGetValue(homeActivityOwner,out prior)||prior!="Claude Desktop")homeActivityOwner.Text="Claude Desktop";
                homeActivityOwner.Visible=true;
                if(homeActivityElapsed.Text!=duration)homeActivityElapsed.Text=duration;
                progress.Maximum=bar.Maximum;progress.Value=bar.Value;progress.Indeterminate=bar.Indeterminate;progress.AnimationMilliseconds=bar.AnimationMilliseconds;
                progress.AccessibleDescription=bar.AccessibleName+" • "+bar.AccessibleDescription+" • "+duration;progress.Invalidate();
            }
        }
        private void SetClaudeDesktopStep(int step,string caption)
        {claudeDesktopProgressStep=step;claudeDesktopInventoryEvidence=caption;RenderUpdate();}
        private async void CheckClaudeDesktopInventory(bool readOnlyReplay=false)
        {
            if(closing||offlineMode||claudeDesktopInventoryOperation!=null||claudeDesktopActivationPending!=null)return;
            var own=new CancellationTokenSource();claudeDesktopInventoryOperation=own;
            long generation=claudeDesktopGuard.Begin();
            ClearClaudeDesktopWatch();
            claudeDesktopProgressClock.Restart();claudeDesktopMonitoringStopped=false;claudeDesktopVerifiedId=null;claudeDesktopTone="neutral";SetClaudeDesktopStep(1,"Checking installation");
            try
            {
                var result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.ClaudeDesktopInventory(),15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                string evidence=DesktopActivation.ClaudeDesktopInventoryStatus(result);
                if(evidence=="package present; identity and Code access not verified")
                {
                    if(!closing)SetClaudeDesktopStep(2,"Checking registered Desktop identity");
                    var registration=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.ClaudeDesktopRegistration(),15000,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    string id=DesktopActivation.SelectClaudeDesktopId(registration);
                    evidence="Package present; supported Desktop registration not confirmed.";
                    Write("[claude-desktop] Registration probe exit="+registration.ExitCode+"; timeout="+registration.TimedOut+"; output complete="+registration.OutputComplete+".");
                    if(id!=null)
                    {
                        if(!closing)SetClaudeDesktopStep(3,"Checking Desktop package integrity");
                        var integrity=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.ClaudeDesktopIntegrity(),40000,own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        string integrityFailure=DesktopActivation.ClaudeDesktopIntegrityFailure(integrity);Write("[claude-desktop] Integrity probe exit="+integrity.ExitCode+"; timeout="+integrity.TimedOut+"; output complete="+integrity.OutputComplete+(integrityFailure==null?"":"; "+integrityFailure)+".");
                        string verifiedId=DesktopActivation.SelectClaudeDesktopId(integrity);
                        bool verified=String.Equals(id,verifiedId,StringComparison.OrdinalIgnoreCase);
                        if(verified&&!closing)claudeDesktopVerifiedId=verifiedId;
                        evidence=verified?"Supported Desktop registration found; activation does not verify connectivity.":"Desktop registration found; package integrity not confirmed.";
                    }
                }
                if(!closing)
                {
                    claudeDesktopInventoryEvidence=evidence.StartsWith("registered package not found",StringComparison.Ordinal)?"Client installation not found; no network check was performed.":evidence=="registered package unhealthy"?"Desktop package or registration needs attention.":evidence=="unknown"?"Desktop verification expired or unavailable.":evidence;
                    claudeDesktopTone=claudeDesktopVerifiedId!=null?"warning":"error";
                    Write("[claude-desktop] "+evidence);
                }
                if(claudeDesktopVerifiedId==null)return;
                // The graphical app uses its own Windows network settings. Never
                // apply the CLI manual proxy or infer app authentication from HTTPS.
                if(mode.Text=="Manual")
                {
                    claudeDesktopInventoryEvidence="Desktop does not inherit the manual CLI proxy.";
                    return;
                }
                var endpoints=new[]{new Uri("https://api.anthropic.com/"),new Uri("https://claude.ai/")};
                SetClaudeDesktopStep(4,"Checking Windows network access");
                var route=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(readOnlyReplay&&!route.CanResumeInterruptedCheck("System"))
                {claudeDesktopTone="warning";claudeDesktopInventoryEvidence=RouteProfile.InterruptedRouteNeedsConfirmation;Write("[claude-desktop] "+claudeDesktopInventoryEvidence);return;}
                if(!await Task.Run(delegate{return route.CheckLocalListener(1500,own.Token);},own.Token))
                {
                    own.Token.ThrowIfCancellationRequested();
                    if(WatchInitialClaudeDesktopTransport(route,generation,own.Token))return;
                    claudeDesktopTone="error";claudeDesktopInventoryEvidence="Configured local proxy is unavailable.";return;
                }
                bool apiReachable=false,websiteWarning=false;
                SetClaudeDesktopStep(5,"Checking Windows network access");
                foreach(var endpoint in endpoints)
                {
                    var probe=await Task.Run(delegate{return route.Probe(endpoint,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    Write("[claude-desktop] "+endpoint.Host+": "+probe.Detail+"; origin status="+probe.Status+"; proxy CONNECT="+probe.ConnectStatus);
                    if(endpoint.Host=="api.anthropic.com"&&probe.Reachable)apiReachable=true;
                    if(!probe.Reachable)
                    {
                        if(apiReachable&&IsAdvisoryClaudeWebsiteFailure(apiReachable,endpoint,probe))
                        {
                            websiteWarning=true;
                            Write("[claude-desktop] claude.ai returned origin HTTP 403 after api.anthropic.com returned an HTTP response. Desktop session and model access remain unverified.");
                            continue;
                        }
                        if(probe.MayObserveSameRoute&&WatchInitialClaudeDesktopTransport(route,generation,own.Token))return;
                        claudeDesktopTone="error";
                        claudeDesktopInventoryEvidence=probe.ExitCode==28?"Network request timed out. Review diagnostic details.":"Windows network check failed; Desktop session not verified.";
                        return;
                    }
                }
                SetClaudeDesktopStep(6,"Checking Windows network access");
                var finalRoute=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!route.SameRoute(finalRoute)){claudeDesktopTone="warning";claudeDesktopInventoryEvidence="Configured route changed. Verify again.";return;}
                if(!websiteWarning&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0&&claudeDesktopGuard.TryComplete(generation))
                {claudeDesktopTone="success";WatchClaudeDesktopRoute(claudeDesktopVerifiedId,route);}
                else claudeDesktopTone="warning";
                claudeDesktopInventoryEvidence=websiteWarning?"claude.ai HTTP 403; API host responded. Desktop session/model access unverified.":"Windows HTTPS verified; Desktop session not verified.";
            }
            catch(OperationCanceledException){if(!closing&&!claudeDesktopMonitoringStopped){claudeDesktopTone="neutral";claudeDesktopInventoryEvidence="Cancelled";}}
            catch(Exception ex){if(!closing&&!claudeDesktopMonitoringStopped){claudeDesktopTone="error";claudeDesktopInventoryEvidence="Check failed — see diagnostics";Write("[claude-desktop] Inventory or network check failed: "+ex.GetType().Name);}}
            finally
            {
                claudeDesktopInventoryOperation=null;claudeDesktopProgressClock.Stop();own.Dispose();
                if(!closing&&!IsDisposed)RenderUpdate();
            }
        }
        private bool WatchInitialClaudeDesktopTransport(RouteProfile route,long generation,CancellationToken token)
        {
            if(closing||token.IsCancellationRequested||claudeDesktopMonitoringStopped||route==null||
                !DesktopActivation.IsClaudeDesktopId(claudeDesktopVerifiedId)||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||!claudeDesktopGuard.TryRevoke(generation))return false;
            WatchClaudeDesktopRoute(claudeDesktopVerifiedId,route);
            claudeDesktopRecoveryAttempts=1;
            claudeDesktopRefreshDue=claudeDesktopRefreshClock.ElapsedMilliseconds+RouteSessionGuard.ReadinessRetryDelayMilliseconds(1);
            claudeDesktopTone="warning";claudeDesktopInventoryEvidence="Connection not verified";claudeDesktopVerifiedId=null;
            Write("[claude-desktop] Initial transport unavailable; same-route recovery scheduled. No app opened.");
            return true;
        }
        private void ClearClaudeDesktopWatch()
        {
            claudeDesktopWatchedRoute=null;claudeDesktopWatchedId=null;
            claudeDesktopRefreshDue=Int64.MaxValue;claudeDesktopRecoveryAttempts=0;
        }
        private void WatchClaudeDesktopRoute(string id,RouteProfile route)
        {
            claudeDesktopWatchedId=id;claudeDesktopWatchedRoute=route;claudeDesktopRecoveryAttempts=0;
            claudeDesktopRefreshDue=claudeDesktopRefreshClock.ElapsedMilliseconds+RouteSessionGuard.DesktopRefreshIntervalMilliseconds;
        }
        private async void MaintainClaudeDesktopReadiness()
        {
            if(offlineMode||closing||updating||claudeDesktopMonitoringStopped||mode.Text=="Manual"||
                claudeDesktopWatchedRoute==null||claudeDesktopInventoryOperation!=null||claudeDesktopActivationPending!=null||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||
                claudeDesktopRefreshClock.ElapsedMilliseconds<claudeDesktopRefreshDue)return;
            RouteProfile expected=claudeDesktopWatchedRoute;
            string id=claudeDesktopWatchedId;
            var own=new CancellationTokenSource();claudeDesktopInventoryOperation=own;
            long generation,startedAt;
            bool renewing=claudeDesktopGuard.TryCaptureRefresh(out generation,out startedAt);
            if(!renewing)generation=claudeDesktopGuard.Begin();
            bool transient=false,healthy=false;
            try
            {
                var endpoints=new[]{new Uri("https://api.anthropic.com/"),new Uri("https://claude.ai/")};
                RouteProfile current;
                try{current=await Task.Run(()=>RouteProfile.Select("System",null,endpoints),own.Token);}
                catch(InvalidOperationException){transient=true;return;}
                own.Token.ThrowIfCancellationRequested();
                if(!expected.SameRoute(current)&&(renewing||!expected.CanRevalidateResolvedRoute("System",current))){transient=true;return;}
                if(!await Task.Run(()=>current.CheckLocalListener(1500,own.Token),own.Token)){transient=true;return;}
                var integrity=await Task.Run(()=>DiagnosticRunner.Run(DesktopActivation.ClaudeDesktopIntegrity(),40000,own.Token),own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!String.Equals(id,DesktopActivation.SelectClaudeDesktopId(integrity),StringComparison.OrdinalIgnoreCase))return;
                foreach(Uri endpoint in endpoints)
                {
                    HttpsProbe probe=await Task.Run(()=>current.Probe(endpoint,own.Token),own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(!probe.Reachable){transient=probe.MayObserveSameRoute;return;}
                }
                RouteProfile finalRoute=await Task.Run(()=>RouteProfile.Select("System",null,endpoints),own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!current.SameRoute(finalRoute)){transient=true;return;}
                if(closing||updating||claudeDesktopMonitoringStopped||!ReferenceEquals(expected,claudeDesktopWatchedRoute)||
                    Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                healthy=renewing?claudeDesktopGuard.TryCompleteRefresh(generation,startedAt):claudeDesktopGuard.TryComplete(generation);
                if(healthy)
                {
                    claudeDesktopVerifiedId=id;claudeDesktopTone="success";claudeDesktopInventoryEvidence="Windows HTTPS verified; Desktop session not verified.";
                    WatchClaudeDesktopRoute(id,current);
                    Write("[claude-desktop] Automatic network recheck passed; Desktop session not verified.");
                }
            }
            catch(OperationCanceledException){}
            catch(Exception){if(!closing&&!own.IsCancellationRequested)Write("[claude-desktop] Automatic network recheck failed.");}
            finally
            {
                if(!healthy&&!closing&&!own.IsCancellationRequested&&!claudeDesktopMonitoringStopped&&
                    ReferenceEquals(expected,claudeDesktopWatchedRoute)&&claudeDesktopGuard.TryRevoke(generation))
                {
                    claudeDesktopTone="warning";claudeDesktopInventoryEvidence="Connection not verified";claudeDesktopVerifiedId=null;
                    if(transient)
                    {
                        claudeDesktopRecoveryAttempts=RouteSessionGuard.AdvanceRecoveryAttempt(claudeDesktopRecoveryAttempts);
                        claudeDesktopRefreshDue=claudeDesktopRefreshClock.ElapsedMilliseconds+RouteSessionGuard.ReadinessRetryDelayMilliseconds(claudeDesktopRecoveryAttempts);
                        Write("[claude-desktop] Readiness unconfirmed; bounded same-route observation scheduled. The app was not restarted.");
                    }
                    else ClearClaudeDesktopWatch();
                }
                claudeDesktopInventoryOperation=null;own.Dispose();
                if(!closing&&!IsDisposed)RenderUpdate();
            }
        }
        private bool CanOpenClaudeDesktop()
        {
            return !offlineMode&&!closing&&!updating&&claudeDesktopInventoryOperation==null&&claudeDesktopActivationPending==null&&ClaudeDesktopNetworkReady(claudeDesktopVerifiedId,claudeDesktopGuard,claudeDesktopTone,mode.Text)&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0;
        }
        private static bool ClaudeDesktopNetworkReady(string id,RouteSessionGuard lease,string tone,string routeMode)
        {return DesktopActivation.IsClaudeDesktopId(id)&&lease.IsFresh()&&tone=="success"&&(routeMode=="System"||routeMode=="Direct");}
        private async void OpenClaudeDesktop()
        {
            if(!CanOpenClaudeDesktop())return;
            if(MessageBox.Show(this,L("Windows opens Claude Desktop using its own network settings. Verify Code access in the official app. Existing sessions are not restarted. Open the app?"),L("Open Claude Desktop"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            if(!CanOpenClaudeDesktop())return;
            var own=new CancellationTokenSource();claudeDesktopInventoryOperation=own;
            claudeDesktopMonitoringStopped=false;
            string expected=claudeDesktopVerifiedId;
            claudeDesktopVerifiedId=null;
            claudeDesktopProgressClock.Restart();SetClaudeDesktopStep(-1,"Checking Desktop package integrity");
            try
            {
                var integrity=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.ClaudeDesktopIntegrity(),40000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                string id=DesktopActivation.SelectClaudeDesktopId(integrity);
                if(closing)return;
                if(id==null||!String.Equals(id,expected,StringComparison.OrdinalIgnoreCase)){string integrityFailure=DesktopActivation.ClaudeDesktopIntegrityFailure(integrity);if(!String.IsNullOrEmpty(integrityFailure))Write("[claude-desktop] Revalidation: "+integrityFailure+".");claudeDesktopInventoryEvidence="Desktop verification expired or unavailable.";return;}
                if(updating||!ClaudeDesktopNetworkReady(id,claudeDesktopGuard,claudeDesktopTone,mode.Text)||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0){claudeDesktopInventoryEvidence="Desktop verification expired or unavailable.";return;}
                claudeDesktopInventoryEvidence="Opening registered Claude Desktop";RenderUpdate();
                var activation=DesktopActivation.RequestClaudeAsync(id,own.Token);
                claudeDesktopActivationPending=activation;
                if(await Task.WhenAny(activation,Task.Delay(20000,own.Token))!=activation)
                {
                    GC.KeepAlive(activation.ContinueWith(t=>GC.KeepAlive(t.Exception),TaskContinuationOptions.OnlyOnFaulted));
                    own.Token.ThrowIfCancellationRequested();
                    if(!closing&&!claudeDesktopMonitoringStopped)claudeDesktopInventoryEvidence="Desktop activation response timed out; app may still open.";
                    return;
                }
                uint processId=await activation;
                own.Token.ThrowIfCancellationRequested();
                string observation=await Task.Run(delegate{return DesktopActivation.ObserveRegisteredProcess(processId,id);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!closing&&!claudeDesktopMonitoringStopped)
                {
                    claudeDesktopVerifiedId=id;
                    claudeDesktopInventoryEvidence="Windows accepted Desktop activation. Actual Desktop connection remains unverified.";
                    Write("[claude-desktop] Activation observation: "+observation+".");
                }
            }
            catch(OperationCanceledException){if(!closing&&!claudeDesktopMonitoringStopped)claudeDesktopInventoryEvidence="Cancelled; an issued Windows activation may still complete.";}
            catch(Exception ex){if(!closing&&!claudeDesktopMonitoringStopped){claudeDesktopInventoryEvidence="Desktop activation failed. Use the official Start menu.";Write("[claude-desktop] Activation failed: "+ex.GetType().Name);}}
            finally
            {
                claudeDesktopInventoryOperation=null;claudeDesktopProgressClock.Stop();own.Dispose();
                if(claudeDesktopActivationPending!=null&&claudeDesktopActivationPending.IsCompleted){GC.KeepAlive(claudeDesktopActivationPending.Exception);claudeDesktopActivationPending=null;}
                if(!closing&&!IsDisposed)RenderUpdate();
            }
        }
        private void StopClaudeDesktopMonitoring()
        {
            if(closing)return;
            claudeDesktopMonitoringStopped=true;ClearClaudeDesktopWatch();claudeDesktopGuard.Invalidate();claudeDesktopVerifiedId=null;claudeDesktopTone="neutral";
            if(claudeDesktopInventoryOperation!=null&&!claudeDesktopInventoryOperation.IsCancellationRequested)claudeDesktopInventoryOperation.Cancel();
            claudeDesktopInventoryEvidence="Desktop monitoring stopped. Close the official app to end its connection.";
            if(claudeDesktopActivationPending!=null)Write("[claude-desktop] An issued Windows activation may still complete.");
            Write("[claude-desktop] Monitoring stopped by user; no app process terminated and no account changes made.");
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
        private static ProcessStartInfo ClaudeInstallCommand(string winget,RouteProfile route)
        {return ClaudeInstallCommand(winget,route,true);}
        private static ProcessStartInfo ClaudeInstallCommand(string winget,RouteProfile route,bool disableInteractivity)
        {
            if(String.IsNullOrEmpty(winget)||!Path.IsPathRooted(winget)||!String.Equals(Path.GetFileName(winget),"winget.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(winget))
                throw new InvalidOperationException("Windows App Installer is unavailable.");
            if(route==null)throw new ArgumentNullException("route");
            string nonInteractive=disableInteractivity?" --disable-interactivity":"";
            return new ProcessStartInfo(winget,"install --id Anthropic.ClaudeCode --exact --source winget --scope user --silent"+nonInteractive+" --accept-package-agreements --accept-source-agreements --verbose-logs "+route.WinGetProxyArguments)
                {UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
        }
        private static HashSet<string> WinGetAdvertisedOptions(string installHelp)
        {
            // WinGet prints comma-separated aliases in the first column, then at least two
            // spaces before the description. Only the install command's own table is evidence.
            const string optionName=@"(?:--[A-Za-z0-9][A-Za-z0-9-]*|-[A-Za-z0-9?])";
            string optionRow=@"^[ \t]*(?<names>"+optionName+@"(?:[ \t]*,[ \t]*"+optionName+@")*)(?=[ \t]{2,}|\t|\r?$)";
            var advertised=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(System.Text.RegularExpressions.Match row in System.Text.RegularExpressions.Regex.Matches(
                installHelp,optionRow,System.Text.RegularExpressions.RegexOptions.Multiline|System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                foreach(string name in row.Groups["names"].Value.Split(','))
                    advertised.Add(name.Trim());
            return advertised;
        }
        internal static string ClaudeInstallCompatibility(string installHelp,RouteProfile route,out bool disableInteractivity)
        {
            disableInteractivity=false;
            if(route==null)return "Selected Windows network route is unavailable; no installation request was sent.";
            if(String.IsNullOrWhiteSpace(installHelp)||installHelp.Length>65536)
                return "Windows App Installer command capabilities could not be verified. No installation request was sent.";
            var advertised=WinGetAdvertisedOptions(installHelp);
            string[] required={"--id","--exact","--source","--scope","--silent","--accept-package-agreements","--accept-source-agreements","--verbose-logs"};
            foreach(string option in required)
                if(!advertised.Contains(option))
                    return "Installed Windows App Installer does not advertise required option "+option+". Update App Installer before retrying; no installation request was sent.";
            string routeOption=route.IsDirect?"--no-proxy":"--proxy";
            if(!advertised.Contains(routeOption))
                return "Installed Windows App Installer cannot enforce the selected network route because "+routeOption+" is unavailable. Update App Installer; no alternate route attempted.";
            disableInteractivity=advertised.Contains("--disable-interactivity");
            return null;
        }
        internal static bool? WinGetProxyOptionState(ProbeResult info)
        {
            if(info==null||info.TimedOut||!info.OutputComplete||info.ExitCode!=0)return null;
            // Only the exact, invariant name of WinGet's read-only admin-setting table row is parsed.
            // Do not report any other --info output (it can contain user paths and source addresses).
            string output=info.StandardOutput??info.Output??"";
            if(output.Length==0||output.Length>24001)return null;
            var rows=System.Text.RegularExpressions.Regex.Matches(output,
                @"^[ \t]*ProxyCommandLineOptions[ \t]{2,}(?<state>Enabled|Disabled)[ \t]*\r?$",
                System.Text.RegularExpressions.RegexOptions.Multiline|System.Text.RegularExpressions.RegexOptions.CultureInvariant|System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if(rows.Count!=1)return null;
            return String.Equals(rows[0].Groups["state"].Value,"Enabled",StringComparison.OrdinalIgnoreCase);
        }
        private const string WinGetProxyOptionBlocked="WinGet blocks command-line route options. No installation request was sent and the network route was not changed.";
        internal static string ClaudeInstallerStage(string snapshot)
        {
            // Fixed English markers only; never export raw console lines, URLs, paths or credentials.
            if(String.IsNullOrEmpty(snapshot)||snapshot.Length>24001)return null;
            if(snapshot.IndexOf("Successfully installed",StringComparison.OrdinalIgnoreCase)>=0)return "Installer reported completion; verifying exit status.";
            if(snapshot.IndexOf("Starting package install",StringComparison.OrdinalIgnoreCase)>=0)return "Installing verified Claude Code package.";
            if(snapshot.IndexOf("Successfully verified installer hash",StringComparison.OrdinalIgnoreCase)>=0)return "Installer integrity verification reported.";
            if(snapshot.IndexOf("Downloading ",StringComparison.OrdinalIgnoreCase)>=0)return "Downloading official Claude Code package.";
            if(snapshot.IndexOf("Found Claude Code",StringComparison.OrdinalIgnoreCase)>=0)return "Official Claude Code package located.";
            return null;
        }
        internal static bool ClaudeInstallNeedsVerification(ProbeResult result)
        {
            // Installer process exit is independent of bounded console capture.
            // Zero exit or explicit already-installed result warrants discovery/startup,
            // not a claim that the application was installed successfully.
            if(result==null||result.TimedOut)return false;
            uint exit=unchecked((uint)result.ExitCode);
            return exit==0||exit==0x8A150061u||exit==0x8A15010Du;
        }
        internal static string SafeWinGetVersion(ProbeResult result)
        {
            if(result==null||result.TimedOut||!result.OutputComplete||result.ExitCode!=0)return "unverified";
            string raw=(result.StandardOutput??result.Output??"").Trim();
            if(raw.Length==0||raw.Length>64)return "unrecognized";
            if(raw.StartsWith("v",StringComparison.OrdinalIgnoreCase))raw=raw.Substring(1);
            Version parsed;
            return Version.TryParse(raw,out parsed)?parsed.ToString():"unrecognized";
        }
        internal static string ClaudeInstallFailure(ProbeResult result)
        {
            if(result==null)return "Installer result unavailable.";
            if(result.TimedOut)return "Installer timed out. Check Windows App Installer and its local logs before retrying.";
            if(result.ExitCode!=0&&unchecked((uint)result.ExitCode)==0x80190193u)return "Installer request denied (HTTP 403). No alternate download attempted.";
            switch(unchecked((uint)result.ExitCode))
            {
                case 0x8A150002u: return "WinGet rejected the command line (APPINSTALLER_CLI_ERROR_INVALID_CL_ARGUMENTS). This is an argument-validation failure, not a reported download failure. Review the recorded App Installer version, supported options and local verbose log; no automatic retry or alternate source attempted.";
                case 0x8A150007u: return "Windows App Installer is too old for the manifest. Update App Installer.";
                case 0x8A150008u: return "Installer download failed. Check the configured network and Windows App Installer logs.";
                case 0x8A150010u: return "No compatible installer for this system or user scope. Review official setup.";
                case 0x8A150011u: case 0x8A15002Du: case 0x8A15003Fu: return "Installer integrity or security check failed. Do not bypass verification.";
                case 0x8A15000Bu: case 0x8A15000Fu: case 0x8A150012u: case 0x8A150015u: case 0x8A150045u: return "WinGet source unavailable or invalid. Review Windows App Installer sources.";
                case 0x8A150014u: return "Official package not found in configured WinGet source. Review official setup.";
                case 0x8A150019u: return "Installer requires administrator privileges. Review official setup; no automatic elevation.";
                case 0x8A15001Au: case 0x8A15003Au: case 0x8A15001Bu: case 0x8A15001Cu: return "Installation blocked by security or policy. No override attempted.";
                case 0x8A150041u: case 0x8A150046u: return "Installer agreements were not accepted.";
                case 0x8A150059u: return "Installed WinGet does not support a required argument. Update Windows App Installer.";
                case 0x8A150102u: return "Another installation is running. Do not start a duplicate installer.";
                case 0x8A150104u: case 0x8A150110u: return "Required installation dependencies unavailable. Review official setup.";
                case 0x8A150105u: return "Insufficient disk space. Free space before retrying.";
                case 0x8A150106u: return "Insufficient memory. Close unused applications before retrying.";
                case 0x8A150107u: return "Installer reports no network connection. Check Windows network.";
                case 0x8A150109u: case 0x8A15010Au: return "Installer reports a required restart. Save work and restart manually.";
                case 0x8A150005u: case 0x8A15010Cu: return "Installer reports cancellation. Check existing installation before retrying.";
                case 0x8A15010Fu: return "Installation blocked by policy. No override attempted.";
                default:return !result.OutputComplete?"Installer output incomplete. Recheck installed client before retrying.":"Installer failed; inspect Windows App Installer local logs. No alternate source attempted.";
            }
        }
        private void SetClaudeInstallOutcome(string outcome,bool installed,bool cancelled=false)
        {
            string next=installed?"Ready to check":"Client discovery failed";
            claudeState.Stage=next;claudeState.Status=outcome;claudeState.Progress=0;
            claudeState.InstallerResult=installed?null:cancelled?"Cancelled":outcome==WinGetProxyOptionBlocked?"Installation blocked":"Installation failed";
            if(installed)claudeState.RepairEligible=false;
            if(tool.SelectedIndex==1){status.Text=outcome;Stage(0,next);}
        }
        private bool ClaudeInstallPolicyBlocked(){return claudeState.InstallerResult=="Installation blocked";}
        private async void InstallMissingClaude()
        {
            if(closing||offlineMode||active!=null||updating||launchPending||tool.SelectedIndex!=1||mode.Text!="System"||ClaudeInstallPolicyBlocked()||(CurrentCheck.Stage!="Client discovery failed"&&!CurrentCheck.RepairEligible))return;
            if(MessageBox.Show(this,L("Install official Claude Code using Windows App Installer and accept its package and source agreements? Existing installations and account data are retained. The Windows network route is unchanged. An access denial stops installation."),L("Install Claude Code"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            if(closing||active!=null||updating||launchPending||tool.SelectedIndex!=1||mode.Text!="System")return;
            var own=new CancellationTokenSource();active=own;installingClaude=true;cancel.Enabled=true;bool installed=false;
            string outcome="Official installation failed; no alternate source attempted.";
            BeginActivity("claude",false,"Installing official Claude Code");
            ShowPage("Connection");
            try
            {
                string alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
                WriteActivity("Running official Windows package manager: Anthropic.ClaudeCode; user scope; one attempt; existing Windows route.");WriteActivity("Verbose WinGet diagnostics are enabled and remain in the local Windows App Installer log directory; launcher output shows install stages, not byte-level progress.");
                string lastStage=null;
                var reporter=new Progress<string>(delegate(string stage){if(!closing&&active==own&&!own.IsCancellationRequested&&installingClaude)SetActivityStep(stage);});
                var installEndpoints=new[]{new Uri("https://cdn.winget.microsoft.com/"),new Uri("https://storage.googleapis.com/")};
                RouteProfile installRoute=await Task.Run(delegate{return RouteProfile.Select("System",null,installEndpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!await Task.Run(delegate{return installRoute.CheckLocalListener(1500,own.Token);},own.Token))throw new InvalidOperationException("Selected Windows proxy listener is unavailable; no installation request was sent.");
                WriteActivity("Checking Windows App Installer version and supported install options before installation.");
                ProcessStartInfo versionInfo=new ProcessStartInfo(alias,"--version"){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};installRoute.Apply(versionInfo);
                ProbeResult versionResult=await Task.Run(delegate{return DiagnosticRunner.Run(versionInfo,10000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(versionResult.TimedOut||!versionResult.OutputComplete||versionResult.ExitCode!=0)throw new InvalidOperationException("Windows App Installer version could not be verified. No installation request was sent.");
                WriteActivity("Windows App Installer version query passed: "+SafeWinGetVersion(versionResult)+".");
                ProcessStartInfo installHelpInfo=new ProcessStartInfo(alias,"install --help"){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};installRoute.Apply(installHelpInfo);
                ProbeResult installHelp=await Task.Run(delegate{return DiagnosticRunner.Run(installHelpInfo,10000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(installHelp.TimedOut||!installHelp.OutputComplete||installHelp.ExitCode!=0)throw new InvalidOperationException("Windows App Installer install options could not be verified. No installation request was sent.");
                bool disableInteractivity;
                string compatibility=ClaudeInstallCompatibility(installHelp.Output,installRoute,out disableInteractivity);
                if(compatibility!=null)throw new InvalidOperationException(compatibility);
                // Help advertises options even when the WinGet admin setting disallows their use.
                // A confirmed block must not silently switch to an implicit proxy or direct route.
                var advertised=WinGetAdvertisedOptions(installHelp.Output);
                string infoArgs=advertised.Contains("--output-locale")?"--info --output-locale en-US":"--info";
                var adminInfo=new ProcessStartInfo(alias,infoArgs){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
                installRoute.Apply(adminInfo);
                ProbeResult adminResult=await Task.Run(delegate{return DiagnosticRunner.Run(adminInfo,10000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                bool? policy=WinGetProxyOptionState(adminResult);
                if(policy==false)throw new InvalidOperationException(WinGetProxyOptionBlocked);
                WriteActivity(policy==true?"WinGet command-line route options are enabled.":"WinGet command-line route setting could not be classified from read-only output.");
                WriteActivity(disableInteractivity?"WinGet supports required install and route options, including non-interactive mode.":"WinGet supports required install and route options; --disable-interactivity is unavailable, using --silent and explicit agreement acceptance.");
                WriteActivity("Validated command options: --id --exact --source --scope --silent "+(disableInteractivity?"--disable-interactivity ":"")+"--accept-package-agreements --accept-source-agreements --verbose-logs "+(installRoute.IsDirect?"--no-proxy":"--proxy")+"; proxy value redacted.");
                ProcessStartInfo installInfo=ClaudeInstallCommand(alias,installRoute,disableInteractivity);installRoute.Apply(installInfo);
                WriteActivity("WinGet route: "+installRoute.Description+"; exact Windows-selected route applied; no alternate route.");
                ProbeResult result=await Task.Run(delegate{return DiagnosticRunner.Run(installInfo,300000,own.Token,delegate(string snapshot){string stage=ClaudeInstallerStage(snapshot);if(stage!=null&&stage!=lastStage){lastStage=stage;((IProgress<string>)reporter).Report(stage);}});},own.Token);
                own.Token.ThrowIfCancellationRequested();
                WriteActivity("Windows package manager result: "+(result.TimedOut?"timeout":"exit "+result.ExitCode+" (0x"+unchecked((uint)result.ExitCode).ToString("X8")+")")+(result.OutputComplete?"":"; console capture incomplete"));
                if(!ClaudeInstallNeedsVerification(result))
                {
                    string detail=ClaudeInstallFailure(result);
                    outcome=detail;WriteActivity("[claude] "+detail);return;
                }
                installed=true;
                outcome=result.ExitCode==0&&result.OutputComplete?"Installation completed; checking installed client.":"Installer exit requires verification of the installed client.";
                SetActivityStep(outcome);
            }
            catch(OperationCanceledException){outcome="Claude Code installation cancelled; check installed client before retrying.";}
            catch(Exception ex){if(!closing){string detail=ex is InvalidOperationException||ex is ArgumentException?ex.Message:"Installation unavailable: "+ex.GetType().Name;outcome=detail;WriteActivity("Installation unavailable: "+detail);}}
            finally
            {
                if(!closing)SetClaudeInstallOutcome(outcome,installed,own.IsCancellationRequested);
                EndActivity(outcome);installingClaude=false;active=null;own.Dispose();
                if(!closing){cancel.Enabled=false;RequestInventory();RenderUpdate();}
            }
            if(installed&&!closing&&tool.SelectedIndex==1)BeginScan();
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
            if(proxyRouteRow!=null)proxyRouteRow.Visible=manual;
            string guidance=mode.Text=="Manual"?(valid?"Manual HTTP proxy selected.":"Enter a valid HTTP proxy address (host and port), or choose another authorized route."):mode.Text=="Direct"?"Direct: uses the existing OS-managed connection.":"System: follows the configured Windows route.";
            bool idle=active==null&&!updating&&!launchPending;
            scan.Enabled=CanRequestCheck(SelectedCheck);
            daily.Enabled=CanRequestCheck(CheckTarget.CodexCli);
            mode.Enabled=folder.Enabled=browse.Enabled=idle;
            proxy.Enabled=idle&&manual;
            string previousGuidance;
            if(!sourceText.TryGetValue(routeHint,out previousGuidance)||previousGuidance!=guidance)routeHint.Text=guidance;
            routeHint.Visible=true;
            if(!valid&&active==null&&!updating)status.Text=guidance;
        }
        private void RenderUpdate()
        {
            RenderRouteInput();
            bool standalone=packageChannel==PackageChannel.Standalone;
            updateButton.Visible=standalone&&ReleaseUpdate.TrustConfigured;
            checkUpdate.Visible=standalone;
            previewDownload.Visible=standalone&&!ReleaseUpdate.TrustConfigured;
            previewApply.Visible=previewDownload.Visible;
            storeUpdate.Visible=packageChannel==PackageChannel.Packaged;
            updateButton.Enabled=standalone&&updates.CanInstall(active!=null||updating||updateCheck!=null,ReleaseUpdate.TrustConfigured);
            checkUpdate.Enabled=standalone&&updateCheck==null&&!updating&&ValidRouteInput(mode.Text,proxy.Text);
            launch.Enabled=CanOpenCli(CurrentCheck);
            storeUpdate.Enabled=active==null&&!updating;
            string summary=standalone?updates.Summary:packageChannel==PackageChannel.Packaged?"Updates are managed by Microsoft Store.":"Package identity unavailable; updates disabled.";
            if(standalone&&!ReleaseUpdate.TrustConfigured&&!String.IsNullOrEmpty(previewSummary))summary=previewSummary;
            updateStatus.Text=summary;
            previewDownload.Enabled=standalone&&!ReleaseUpdate.TrustConfigured&&PreviewFresh()&&updateCheck==null&&!updating;
            previewApply.Enabled=CanApplyDownloadedPreview();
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
            previewDetails.Text=previewNotice!=null&&PreviewFresh()?(previewNotice.IsPublicRelease?"ZIP SHA-256: ":"EXE SHA-256: ")+previewNotice.Digest:"Checks release metadata only. No automatic installation.";
            desktop.Enabled=DesktopCanOpen();
            autoUpdates.Enabled=standalone;
            autoRepair.Enabled=autoRepairClaude.Enabled=active==null&&!updating;
            RenderWorkspaceState();
            installPreview.Enabled=standalone&&active==null&&!updating;
        }
        private void RenderWorkspaceState()
        {
            RefreshOwnedCliControls();
            bool idle=active==null&&!updating&&!launchPending;
            chooseCodex.Enabled=chooseClaude.Enabled=CanSwitchProvider();
            chooseOpenBot.Enabled=CanSwitchProvider()&&active==null;
            bool codexSelected=tool.Text=="Codex CLI";
            if(openAiActions!=null)openAiActions.Visible=!openBotSelected&&codexSelected;
            if(anthropicActions!=null)anthropicActions.Visible=!openBotSelected&&!codexSelected;
            ((WorkspacePage)pages["Home"]).SetPersistentRail(!openBotSelected&&!codexSelected);
            ((WorkspacePage)pages["Clients"]).SetPersistentRail(!codexSelected);
            SyncHomeProgress();
            if(managedCliPreview)
            {
                codexDisconnect.AccessibleDescription=claudeDisconnect.AccessibleDescription=L("Exit active work in the official client first. Disconnect will stop all remaining launcher-owned processes for this CLI.");
                desktopStopMonitoring.AccessibleDescription=claudeDesktopStopMonitoring.AccessibleDescription=L("Stops launcher checks. Does not close the desktop app.");
            }
            desktopHint.Visible=!openBotSelected&&codexSelected&&mode.Text=="Manual";
            status.Visible=!openBotSelected&&!idle&&!desktopChecking&&!activityRunning;
            readinessSummary.Visible=false;
            bool claudeSignInHelp=!codexSelected&&claudeState.Stage=="Sign-in unconfirmed";
            missingClientSetup.Visible=!openBotSelected&&idle&&(CurrentCheck.Stage=="Client discovery failed"||CurrentCheck.RepairEligible||claudeSignInHelp);
            bool claudePolicyBlocked=!codexSelected&&ClaudeInstallPolicyBlocked();
            bool showInstall=idle&&!codexSelected&&!claudePolicyBlocked&&(CurrentCheck.Stage=="Client discovery failed"||CurrentCheck.RepairEligible);
            installClaudeDetails.Visible=showInstall;installClaude.Visible=!openBotSelected&&showInstall;
            installClaude.Enabled=installClaudeDetails.Enabled=idle&&!codexSelected&&!claudePolicyBlocked&&mode.Text=="System";
            claudeSetupDetails.Visible=idle&&(claudePolicyBlocked||claudeSignInHelp);
            repairDetails.Visible=idle&&CurrentCheck.RepairEligible;repairNow.Visible=!openBotSelected&&idle&&CurrentCheck.RepairEligible;repairNow.Enabled=repairDetails.Enabled=idle&&ValidRouteInput(mode.Text,proxy.Text);
            desktopHome.Enabled=desktopDetailsOpen.Enabled=desktop.Enabled=DesktopCanOpen();desktopCheck.Enabled=desktopDetailsCheck.Enabled=CanRequestCheck(CheckTarget.CodexDesktop);
            desktopStopMonitoring.Enabled=managedCliPreview&&!closing&&!codexDesktopMonitoringStopped&&(desktopChecking||desktopRefresh!=null||desktopVerifiedRoute!=null||desktopActivationPending!=null);
            launch.Enabled=CanOpenCli(CurrentCheck);
            if(desktopDiagnosticActions!=null)desktopDiagnosticActions.Visible=codexSelected;
            desktopActionHeading.Visible=codexSelected;
            desktopLaunchState.Visible=codexSelected&&!String.IsNullOrEmpty(desktopLaunchEvidence);
            string previousLaunch;if(!sourceText.TryGetValue(desktopLaunchState,out previousLaunch)||previousLaunch!=(desktopLaunchEvidence??""))desktopLaunchState.Text=desktopLaunchEvidence??"";
            string cliHeading=codexSelected?"Codex CLI":"Claude Code CLI";
            if(cliActionHeading.Text!=cliHeading)cliActionHeading.Text=cliHeading;
            desktopHome.AccessibleName=L("Open Codex Desktop");
            desktopHelp.Visible=codexSelected;desktopHelp.Enabled=!closing;
            desktopDetailsCheck.Visible=desktopDetailsOpen.Visible=codexSelected;
            claudeDesktopClientsCheck.Visible=claudeDesktopClientsOpen.Visible=true;
            desktopRepair.Visible=codexSelected&&idle&&desktopRepairSuggested;desktopRepair.Enabled=idle;
            string openTitle=codexSelected?"Open Codex CLI":"Open Claude Code CLI";
            string oldTitle;
            if(!sourceText.TryGetValue(launch,out oldTitle)||oldTitle!=openTitle)launch.Text=openTitle;
            claudeCheck.Enabled=CanRequestCheck(CheckTarget.ClaudeCli);
            codexOpen.Enabled=CanOpenCli(codexState);claudeOpen.Enabled=CanOpenCli(claudeState);
            claudeDesktopOpen.Enabled=CanOpenClaudeDesktop();
            claudeDesktopStopMonitoring.Enabled=!closing&&!claudeDesktopMonitoringStopped&&((claudeDesktopInventoryOperation!=null&&!claudeDesktopInventoryOperation.IsCancellationRequested)||(claudeDesktopActivationPending!=null&&!claudeDesktopActivationPending.IsCompleted)||claudeDesktopWatchedRoute!=null||ClaudeDesktopNetworkReady(claudeDesktopVerifiedId,claudeDesktopGuard,claudeDesktopTone,mode.Text));
            claudeDesktopInventoryButton.Enabled=CanRequestCheck(CheckTarget.ClaudeDesktop);
            claudeDesktopClientsCheck.Enabled=claudeDesktopInventoryButton.Enabled;
            claudeDesktopClientsOpen.Enabled=claudeDesktopOpen.Enabled;
            RenderQueueCancel(codexDisconnect,CheckTarget.CodexCli);
            RenderQueueCancel(claudeDisconnect,CheckTarget.ClaudeCli);
            RenderQueueCancel(desktopStopMonitoring,CheckTarget.CodexDesktop);
            RenderQueueCancel(claudeDesktopStopMonitoring,CheckTarget.ClaudeDesktop);
            SetToolState(claudeDesktopClientsState,claudeDesktopInventoryOperation!=null?"busy":claudeDesktopTone,claudeDesktopInventoryEvidence);
            string claudeDesktopCaption=claudeDesktopInventoryOperation!=null?"Connecting…":claudeDesktopTone=="error"?"Connection failed":claudeDesktopTone=="warning"?"Not verified":claudeDesktopTone=="success"?"Network connected":"Connect";
            SetConnectionButton(claudeDesktopInventoryButton,claudeDesktopInventoryOperation!=null?"busy":claudeDesktopTone,claudeDesktopCaption,"Claude Desktop",CheckTarget.ClaudeDesktop);
            string clientsCheckCaption=connectionQueue.Contains(CheckTarget.ClaudeDesktop)?"Queued":"Check Claude Desktop";
            string priorClientsCheck;
            if(!sourceText.TryGetValue(claudeDesktopClientsCheck,out priorClientsCheck)||priorClientsCheck!=clientsCheckCaption)claudeDesktopClientsCheck.Text=clientsCheckCaption;
            SetToolState(claudeDesktopInventoryLabel,claudeDesktopInventoryOperation!=null?"busy":claudeDesktopTone,claudeDesktopInventoryEvidence);
            claudeDesktopOpen.AccessibleName=L("Open Claude Desktop");
            string hint=mode.Text=="Manual"?"Desktop does not inherit the manual CLI proxy.":desktopTone=="error"?"Desktop verification expired or unavailable.":desktopRegistration!=null?"Supported Desktop registration found; activation does not verify connectivity.":"Desktop uses its own network settings. CLI checks are separate.";
            string hintPrior;if(!sourceText.TryGetValue(desktopHint,out hintPrior)||hintPrior!=hint)desktopHint.Text=hint;
            daily.Tag="secondary";
            chooseCodex.SelectedClient=!openBotSelected&&tool.SelectedIndex==0;chooseClaude.SelectedClient=!openBotSelected&&tool.SelectedIndex==1;
            chooseCodex.AccessibleDescription=L(chooseCodex.SelectedClient?"Selected tool":"Select this tool");chooseClaude.AccessibleDescription=L(chooseClaude.SelectedClient?"Selected tool":"Select this tool");
            chooseCodex.Invalidate();chooseClaude.Invalidate();
            bool canCancel=active!=null&&!active.IsCancellationRequested;
            // One persistent cancel action; avoid duplicate rows and layout growth on Home/Connection.
            cancel.Visible=cancelDetails.Visible=false;cancelGlobal.Visible=active!=null;
            cancel.Enabled=cancelDetails.Enabled=cancelGlobal.Enabled=canCancel;
            if(activityRunning)SyncActivityProgress();
            bool valid=ValidRouteInput(mode.Text,proxy.Text);

            // Claude HTTPS/auth alone does not establish a live provider session.
            bool codexBusy=(activityRunning&&activityClient=="codex")||(launchPending&&codexSelected);
            bool claudeBusy=installingClaude||(activityRunning&&activityClient=="claude")||(launchPending&&!codexSelected);
            string cliTone=ToneFor(CurrentCheck,codexSelected,codexSelected?codexBusy:claudeBusy,valid);
            connectionTone=installingClaude?"busy":codexSelected?CombinedTone(cliTone,desktopChecking?"busy":desktopTone):CombinedTone(cliTone,claudeDesktopInventoryOperation!=null?"busy":claudeDesktopTone);
            string codexCaption=ClientConnectionCaption(codexState,ToneFor(codexState,true,codexBusy,valid),false,valid);
            string claudeCaption=ClientConnectionCaption(claudeState,ToneFor(claudeState,false,claudeBusy,valid),installingClaude,valid);
            bool desktopNetworkBusy=desktopChecking&&desktopTone!="success";
            string desktopCaption=desktopNetworkBusy?"Connecting…":desktopEvidence=="Cancelled"?"Cancelled":desktopTone=="error"?"Connection failed":desktopTone=="warning"?"Not verified":desktopTone=="success"?"Network connected":"Connect";
            if(active!=null&&active.IsCancellationRequested)
            {
                if(codexBusy)codexCaption="Cancelling…";
                if(claudeBusy)claudeCaption="Cancelling…";
                if(desktopNetworkBusy)desktopCaption="Cancelling…";
            }
            SetConnectionButton((WorkspaceButton)daily,ToneFor(codexState,true,codexBusy,valid),codexCaption,"Codex CLI",CheckTarget.CodexCli);
            SetConnectionButton(claudeCheck,ToneFor(claudeState,false,claudeBusy,valid),claudeCaption,"Claude Code CLI",CheckTarget.ClaudeCli);
            SetConnectionButton(desktopCheck,desktopNetworkBusy?"busy":desktopTone,desktopCaption,"Codex Desktop",CheckTarget.CodexDesktop);
            SetConnectionButton(desktopDetailsCheck,desktopNetworkBusy?"busy":desktopTone,desktopCaption,"Codex Desktop",CheckTarget.CodexDesktop);
            SetConnectionButton((WorkspaceButton)scan,cliTone,codexSelected?codexCaption:claudeCaption,codexSelected?"Codex CLI":"Claude Code CLI",SelectedCheck);
            SetToolState(desktopStateText,desktopNetworkBusy?"busy":desktopTone,desktopRegistration!=null||desktopTone=="error"||desktopEvidence=="Cancelled"?desktopEvidence:null);
            SetToolState(codexStateText,((WorkspaceButton)daily).StatusTone,((WorkspaceButton)daily).StatusTone=="error"||(((WorkspaceButton)daily).StatusTone=="warning"&&codexState.Stage=="Connection not verified"&&codexState.Route!=null)?codexState.Status:codexState.Route!=null&&codexState.Guard.IsFresh()?codexState.Auth?(codexState.Doctor?"Network checks passed":"WebSocket or HTTP not confirmed."):"Local sign-in not confirmed":null);
            SetToolState(claudeStateText,claudeCheck.StatusTone,claudeState.InstallerResult!=null||claudeCheck.StatusTone=="error"||claudeState.WebsiteWarning||claudeState.Stage=="Sign-in unconfirmed"||(claudeCheck.StatusTone=="warning"&&claudeState.Route!=null&&claudeState.Stage=="Connection not verified")?claudeState.Status:claudeState.Route!=null&&claudeState.Guard.IsFresh()?claudeState.Auth?"HTTPS and local sign-in verified; model not tested.":"Local sign-in not confirmed":null);
            var connectionButton=(WorkspaceButton)navigation["Connection"];
            RenderOpenBot();
            connectionButton.StatusTone=connectionTone;
            connectionButton.AccessibleDescription=L(connectionTone=="success"?"Readiness checks passed":connectionTone=="busy"?"Checking environment":(connectionTone=="warning"||connectionTone=="error")?"Review check results":"Ready to check");
            ApplyTheme(connectionButton,theme.Text!="Light");
            string summary=connectionTone=="busy"?"Checking environment":!valid?"Network settings need attention":connectionTone=="success"?"Readiness checks passed":connectionTone=="warning"||connectionTone=="error"?"Review check results":"Ready to check";
            string prior;if(!sourceText.TryGetValue(readinessSummary,out prior)||prior!=summary)readinessSummary.Text=summary;
            readinessSummary.Tag=connectionTone=="success"?"success-text":connectionTone=="error"?"error-text":connectionTone=="warning"?"warning-text":"muted";ApplyTheme(readinessSummary,theme.Text!="Light");
            string session;if(sourceText.TryGetValue(sessionStatus,out session))
            {
                homeSession.Visible=!openBotSelected&&session!="No session started by this launcher.";
                string old;if(!sourceText.TryGetValue(homeSession,out old)||old!=session)sourceText[homeSession]=session;
                string display=L(session);bool previousTranslating=translating;
                translating=true;try{if(homeSession.Text!=display)homeSession.Text=display;}
                finally{translating=previousTranslating;}
            }
            Control homePage;
            if(pages.TryGetValue("Home",out homePage)&&homePage.Visible)homePage.PerformLayout();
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
            if(state.InstallerResult=="Cancelled"||state.Stage=="Cancelled")return "neutral";
            if(state.InstallerResult=="Installation blocked"||(!codex&&state.Stage=="Sign-in unconfirmed"))return "warning";
            if(state.Stage=="Check failed"||state.Stage=="Endpoint check stopped"||state.Stage=="Client discovery failed")return "error";
            if(state.Guard.IsFresh()&&state.Route!=null)
                return state.Auth&&(!codex||state.Doctor)&&!state.WebsiteWarning?"success":"warning";
            if(state.Route!=null&&state.Stage=="Connection not verified")return "warning";
            return "neutral";
        }
        private static string ClientConnectionCaption(ClientCheck state,string tone,bool installing,bool valid)
        {
            if(installing)return "Installing…";
            if(tone=="busy")return "Connecting…";
            if(!valid)return "Check network settings";
            if(state.InstallerResult!=null)return state.InstallerResult;
            if(state.Stage=="Cancelled")return "Cancelled";
            if(state.Stage=="Client discovery failed")return "Not installed";
            if(state.Stage=="Sign-in unconfirmed")return "Sign-in unconfirmed";
            if(tone=="error")return "Connection failed";
            if(tone=="success")return "Network connected";
            if(state.Guard.IsFresh()&&state.Route!=null&&!state.Auth)return "Sign-in unconfirmed";
            if(tone=="warning")return "Not verified";
            return "Connect";
        }
        private void SetStatusButton(WorkspaceButton button,string tone,string caption,string client)
        {
            bool changed=button.StatusTone!=tone;button.StatusTone=tone;
            string prior;if(!sourceText.TryGetValue(button,out prior)||prior!=caption)button.Text=caption;
            button.AccessibleName=client+" — "+L(caption);
            button.AccessibleDescription=L(tone=="success"?(client=="Codex Desktop"?"Desktop engine network verified; session not verified.":"Network checks passed"):tone=="busy"?"Operation in progress":tone=="warning"||tone=="error"?"Review check results":"Connect");
            string glyph=caption=="Cancelled"||caption=="Cancelling…"?"Cancel":caption=="Installing…"?"Download":tone=="busy"?"Connection":tone=="success"?"Check":tone=="error"?"Error":tone=="warning"?"Warning":"Plug";
            bool glyphChanged=button.Glyph!=glyph;button.Glyph=glyph;
            if(changed||button.Dark!=(theme.Text!="Light"))ApplyTheme(button,theme.Text!="Light");
            else if(glyphChanged)button.Invalidate();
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
            InstallPreviewWithPrompt(Application.ExecutablePath,null);
        }
        private void InstallPreviewWithPrompt(string source,PreviewNotice downloaded)
        {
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
                AddWide(panel,hint);AddWide(panel,new Label{AutoSize=true,Text="EXE SHA-256"});AddWide(panel,digest);AddWide(panel,Actions(ok,no));
                dialog.Controls.Add(panel);dialog.AcceptButton=ok;dialog.CancelButton=no;
                if(UiLanguage.IsRtl(uiLanguage)){panel.RightToLeft=RightToLeft.Yes;digest.RightToLeft=RightToLeft.No;}
                ApplyTheme(dialog,theme.Text=="Dark");
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(active!=null||updating)return;
                try
                {
                    string expected=digest.Text.Trim().ToLowerInvariant();
                    if(downloaded==null)PreviewInstall.InstallCurrent(source,expected);
                    else
                    {
                        if(!CanApplyDownloadedPreview()||downloaded!=previewNotice)return;
                        PreviewInstall.InstallDownloaded(source,Application.ExecutablePath,downloaded.Version,expected);
                    }
                    MessageBox.Show(this,L("Preview installed. Open VDL (Preview) from the Start menu."),L("Install preview"));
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
                    dialog.Text="VDL | "+L("Device readiness");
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
        private bool CanApplyDownloadedPreview()
        {
            return !offlineMode&&!closing&&packageChannel==PackageChannel.Standalone&&!ReleaseUpdate.TrustConfigured&&
                updateCheck==null&&!updating&&active==null&&!ConnectionWorkerBusy()&&PreviewFresh()&&previewNotice.IsPublicRelease;
        }
        private void InstallDownloadedPreview()
        {
            if(!CanApplyDownloadedPreview())return;
            PreviewNotice captured=previewNotice;
            string source;
            using(var picker=new OpenFileDialog { Title=L("Install preview"), Filter="VDL (*.exe)|*.exe", CheckFileExists=true, Multiselect=false })
            {
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                source=picker.FileName;
            }
            if(!CanApplyDownloadedPreview()||captured!=previewNotice)return;
            InstallPreviewWithPrompt(source,captured);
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
            string url=PreviewFresh()?previewNotice.EvidencePage:"https://github.com/Vaumis/VDL/blob/develop/route-session-guard/docs/BUILD-EVIDENCE.md";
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
            if(MessageBox.Show(this,UiLanguage.Format(uiLanguage,"Download and verify version {0}? The current version will be retained.",candidate.Version.ToString(3)),L("VDL update"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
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
                if(MessageBox.Show(this,L("Signature and integrity verified. Activate this update? Existing client sessions will not be stopped."),L("VDL update"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)==DialogResult.OK)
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
            try { Process.Start(new ProcessStartInfo("https://github.com/Vaumis/VDL/releases") { UseShellExecute = true }); }
            catch (Exception) { Write("Could not open project releases in the browser."); }
        }
        private void Stage(int value, string description,ClientCheck owner=null)
        {
            if(owner==null)owner=CurrentCheck;owner.Progress=value;owner.Stage=description;
            if(owner==CurrentCheck){progress.Value=value;progress.Invalidate();phase.Text=description;}
            if(activityRunning&&activityIsCli){SetActivityProgress(value,6,false);SetActivityStep(description);}
            RenderWorkspaceState();
        }
        private void SaveAppearance()
        {
            new AppearancePreferences(theme.Text,uiLanguage,autoUpdates.Checked).Save(appearancePath);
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
        private void SaveOpenBotPreferences()
        {
            new OpenBotRoutePreferences(OpenBotSelectedMode(),openBotProxy.Text,openBotExecutable).Save(OpenBotRoutePreferences.DefaultPath());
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
                var a=AppearancePreferences.Load(appearancePath);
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
        private static WorkspaceCard ToolGroup(int rows,bool withStop)
        {
            int[] widths=withStop?new[]{25,25,23,27}:new[]{30,35,35};
            var grid=new WorkspaceCard{ColumnCount=widths.Length,RowCount=rows,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,Padding=new Padding(12,8,12,8),Margin=new Padding(0,0,0,8),Tag="card"};
            foreach(int width in widths)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,width));
            return grid;
        }
        private static void AddToolState(TableLayoutPanel grid,int row,Label label)
        {
            var rowHeight=new RowStyle(SizeType.Absolute,24);
            grid.RowStyles.Add(rowHeight);
            ConfigureLabel(label,"Not checked");label.Tag="muted";
            label.AutoSize=false;label.MaximumSize=Size.Empty;label.Dock=DockStyle.Fill;
            grid.Controls.Add(label,0,row);grid.SetColumnSpan(label,grid.ColumnCount);
            // A full-span auto-sized label can be clipped in the last table row
            // after asynchronous text changes. Measure the actual wrapped text.
            Action fitLabel=delegate{
                int width=Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal-label.Margin.Horizontal);
                TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl;
                if(label.RightToLeft==RightToLeft.Yes)flags|=TextFormatFlags.RightToLeft;
                int height=Math.Max(label.Font.Height,TextRenderer.MeasureText(label.Text,label.Font,new Size(width,Int32.MaxValue),flags).Height)+label.Margin.Vertical+2;
                if(rowHeight.Height!=height){rowHeight.Height=height;grid.PerformLayout();}
            };
            grid.SizeChanged+=delegate{fitLabel();};label.TextChanged+=delegate{fitLabel();};label.FontChanged+=delegate{fitLabel();};label.RightToLeftChanged+=delegate{fitLabel();};
            fitLabel();
        }
        private void SetToolState(Label label,string tone,string evidence)
        {
            string source=tone=="busy"?"Checking environment":tone=="error"?(evidence??"Check failed — see diagnostics"):evidence??(tone=="warning"?"Review check results":tone=="success"?"Readiness checks passed":"Not checked");
            string value=L(source),old;
            bool previousTranslating=translating;
            if(!sourceText.TryGetValue(label,out old)||old!=source)
            {
                sourceText[label]=source;
                translating=true;
                try{if(label.Text!=value)label.Text=value;}
                finally{translating=previousTranslating;}
            }
            else if(label.Text!=value)
            {
                translating=true;
                try{label.Text=value;}
                finally{translating=previousTranslating;}
            }
            label.Tag=tone=="success"?"success-text":tone=="error"?"error-text":tone=="warning"?"warning-text":"muted";
            ApplyTheme(label,theme.Text!="Light");
        }
        private bool MayHaveOwnedCliProcesses()
        {
            if(codexState.DisconnectPending||claudeState.DisconnectPending||managedPendingLaunch!=null)return true;
            try{return ownedCli.ActiveTrees("codex")>0||ownedCli.ActiveTrees("claude")>0;}
            catch(Exception){return true;} // Unavailable accounting cannot establish safe exit.
        }
        private bool CanDisconnectOwnedCli(string client)
        {
            var state=client=="codex"?codexState:claudeState;
            return managedCliPreview&&!closing&&(state.DisconnectPending||managedPendingLaunch==client||ownedCli.ActiveTrees(client)>0||(state.Route!=null&&(client=="codex"||(state.Guard.IsFresh()&&state.Auth&&!state.WebsiteWarning)))||
                (client=="codex"&&(codexRecoveryPending||codexRefresh!=null||codexRecoveryAttempts>0))||
                (client=="claude"&&(claudeRecoveryPending||claudeRefresh!=null||claudeRecoveryAttempts>0))||
                (active!=null&&activityRunning&&activityIsCli&&activityClient==client&&!updating));
        }
        private void DisconnectOwnedCli(string client,bool confirmedOfflineFixture=false)
        {
            if(closing)return;
            try
            {
                bool canDisconnect;
                try{canDisconnect=CanDisconnectOwnedCli(client);}
                catch(Exception){canDisconnect=managedCliPreview&&!closing;}
                if(!canDisconnect)return;
                if(!(offlineMode&&confirmedOfflineFixture)&&MessageBox.Show(this,L("Exit active work in the official client first. Disconnect will stop all remaining launcher-owned processes for this CLI."),L("Disconnect"),MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
                if(closing)return;
                var state=client=="codex"?codexState:claudeState;
                if(client=="codex")codexDisconnectGeneration++;else claudeDisconnectGeneration++;
                // Cancel only an explicitly owned CLI check, not an update or another provider's work.
                if(active!=null&&activityRunning&&activityIsCli&&activityClient==client&&!updating)active.Cancel();
                if(state==codexState)StopCodexRefresh();else StopClaudeRefresh();
                state.Reset();
                state.DisconnectPending=true;
                state.DisconnectRequestedAt=codexRefreshClock.ElapsedMilliseconds;
                state.DisconnectWarningShown=false;
                state.Session="CLI termination requested; waiting for owned process exit.";
                if(CurrentCheck==state)sessionStatus.Text=state.Session;
                bool stopped=ownedCli.Disconnect(client);
                Write("["+client+"] Explicit managed CLI disconnect requested.");
                if(stopped)CompleteOwnedDisconnect(client,state);
            }
            catch(Exception ex)
            {
                var state=client=="codex"?codexState:claudeState;
                if(state.DisconnectPending)
                {
                    state.DisconnectWarningShown=true;
                    state.Session="CLI termination not confirmed. Retry Disconnect or exit the owned console.";
                    if(CurrentCheck==state)sessionStatus.Text=state.Session;
                }
                Write("["+client+"] Managed disconnect could not be confirmed: "+ex.GetType().Name);
            }
            RefreshOwnedCliControls();RenderUpdate();
        }
        private void CompleteOwnedDisconnect(string client,ClientCheck state)
        {
            foreach(var entry in new List<KeyValuePair<DiagnosticRunner.OwnedInteractiveSession,ClientCheck>>(managedObservations))
                if(entry.Value==state)managedObservations.Remove(entry.Key);
            ownedCli.ReapCompleted(client);
            state.DisconnectPending=false;state.DisconnectWarningShown=false;
            RenderRouteInput();
            state.Session="All launcher-owned CLI processes ended; other sessions unchanged.";
            if(CurrentCheck==state)sessionStatus.Text=state.Session;
            Write("["+client+"] Owned job accounting confirms no active processes.");
        }
        private void RefreshOwnedCliControls()
        {
            if(!managedCliPreview||closing||refreshingOwnedCliControls)return;
            refreshingOwnedCliControls=true;
            try
            {
            foreach(string client in new[]{"codex","claude"})
            {
                var state=client=="codex"?codexState:claudeState;
                var button=client=="codex"?codexDisconnect:claudeDisconnect;
                try
                {
                    if(state.DisconnectPending)
                    {
                        if(ownedCli.ActiveTrees(client)==0)CompleteOwnedDisconnect(client,state);
                        else if(!state.DisconnectWarningShown&&codexRefreshClock.ElapsedMilliseconds-state.DisconnectRequestedAt>=10000)
                        {
                            state.DisconnectWarningShown=true;
                            state.Session="CLI termination not confirmed. Retry Disconnect or exit the owned console.";
                            if(CurrentCheck==state)sessionStatus.Text=state.Session;
                            Write("["+client+"] Owned processes remain active after termination request; no additional termination issued automatically.");
                        }
                    }
                    else
                    {
                        foreach(var entry in new List<KeyValuePair<DiagnosticRunner.OwnedInteractiveSession,ClientCheck>>(managedObservations))
                        {
                            if(entry.Value!=state)continue;
                            int exit;
                            if(!entry.Key.TryGetRootExit(out exit))continue;
                            bool thisTreeActive=entry.Key.HasActiveProcesses;
                            int runningRoots=ownedCli.RunningRoots(client),activeTrees=ownedCli.ActiveTrees(client),activeProcesses=ownedCli.ActiveProcesses(client);
                            string evidence=thisTreeActive?"CLI root ended; owned descendants remain active.":exit==0?"Latest CLI process ended.":DiagnosticRunner.IsConsoleControlExit(exit)?"CLI console interrupted; source unknown.":"Latest CLI process ended with an error. Review diagnostics.";
                            managedObservations.Remove(entry.Key);
                            state.Session=evidence;
                            if(CurrentCheck==state)sessionStatus.Text=state.Session;
                            Write("["+client+"] Managed CLI root exited; exit code "+exit+"; running roots="+runningRoots+"; active owned trees="+activeTrees+"; active owned processes="+activeProcesses+"; explicit disconnect pending="+state.DisconnectPending+"; "+DiagnosticRunner.DescribeInteractiveExit(exit)+". No automatic restart or termination was issued.");
                        }
                        int reaped=ownedCli.ReapCompleted(client);
                        if(reaped>0&&ownedCli.ActiveTrees(client)==0&&state.Session=="CLI root ended; owned descendants remain active.")
                        {
                            state.Session="All observed launcher-owned CLI processes ended.";
                            if(CurrentCheck==state)sessionStatus.Text=state.Session;
                            Write("["+client+"] Last observed owned process tree ended.");
                        }
                    }
                    button.Enabled=connectionQueue.Contains(client=="codex"?CheckTarget.CodexCli:CheckTarget.ClaudeCli)||CanDisconnectOwnedCli(client);
                }
                catch(Exception)
                {
                    // An accounting failure for one provider must not hide the other
                    // provider's state or remove its explicit cleanup action.
                    button.Enabled=!closing;
                }
            }
            }
            finally{refreshingOwnedCliControls=false;}
        }
        private static void AddToolRow(TableLayoutPanel grid,int row,string name,Button check,Button open,Button stop)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var caption=new Label{Text=name,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(4,4,4,4)};
            grid.Controls.Add(caption,0,row);
            foreach(var button in new[]{check,open,stop})
            {
                if(button==null)continue;
                button.AutoSize=false;button.Height=38;button.MinimumSize=new Size(0,38);button.Dock=DockStyle.Fill;
                button.Padding=new Padding(4,2,4,2);button.Margin=new Padding(3,3,3,3);
            }
            grid.Controls.Add(check,1,row);grid.Controls.Add(open,2,row);if(stop!=null)grid.Controls.Add(stop,3,row);
        }
        private static TableLayoutPanel SettingsRouteRow(string caption,Control input)
        {
            int height=Math.Max(44,input.MinimumSize.Height+8);
            var row=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=false,Height=height,MinimumSize=new Size(0,height),Margin=Padding.Empty,Tag="card"};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,122));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            AddRow(row,0,caption,input);
            return row;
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
            control.BackColor = control is WorkspaceBrand ? Color.Transparent : control is TextBoxBase || control is ComboBox || control is Button || Object.Equals(control.Tag, "sidebar") || Object.Equals(control.Tag,"card") ? surface : bg;
            control.ForeColor = fg;
            if(control==openBotManual)
            {
                var option=(CheckBox)control;
                option.FlatStyle=FlatStyle.Flat;
                option.UseVisualStyleBackColor=false;
                option.BackColor=surface;
                option.FlatAppearance.CheckedBackColor=surface;
                option.FlatAppearance.MouseDownBackColor=surface;
                option.FlatAppearance.MouseOverBackColor=surface;
                option.FlatAppearance.BorderColor=fg;
                ((WorkspaceCheckBox)option).Dark=dark;
            }
            if(control is TextBoxBase)((TextBoxBase)control).BorderStyle=control.Parent is WorkspacePathField?BorderStyle.None:SystemInformation.HighContrast?BorderStyle.Fixed3D:BorderStyle.FixedSingle;
            if(control is WorkspacePathField)((WorkspacePathField)control).Dark=dark;
            if(control is WorkspaceScrollRail){((WorkspaceScrollRail)control).Dark=dark;control.Invalidate();}
            if(control is WorkspaceProgress){control.BackColor=SystemInformation.HighContrast?SystemColors.ControlDark:dark?Color.FromArgb(62,67,74):Color.FromArgb(205,199,189);control.ForeColor=dark?Color.FromArgb(44,151,157):Color.FromArgb(17,109,117);control.Invalidate();}
            if(control is FlowLayoutPanel&&control.Parent!=null&&Object.Equals(control.Parent.Tag,"card"))control.BackColor=surface;
            if(control is Label)
            {
                control.BackColor=Color.Transparent;
                if(Object.Equals(control.Tag,"wordmark")&&!SystemInformation.HighContrast)control.ForeColor=dark?Color.FromArgb(184,231,209):Color.FromArgb(33,91,75);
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
                if(combo==mode)combo.ItemHeight=Math.Max(28,combo.Font.Height+12);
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
                if(wb.StatusTone=="busy"){wb.BackColor=dark?Color.FromArgb(33,59,64):Color.FromArgb(218,237,235);wb.ForeColor=dark?Color.FromArgb(110,203,201):Color.FromArgb(17,109,117);wb.FlatAppearance.BorderColor=wb.ForeColor;}
                if(wb.StatusTone=="success")wb.BackColor=dark?Color.FromArgb(29,66,47):Color.FromArgb(217,239,222);
                if(wb.StatusTone=="warning")wb.BackColor=dark?Color.FromArgb(66,53,32):Color.FromArgb(250,237,204);
                if(wb.StatusTone=="error")wb.BackColor=dark?Color.FromArgb(70,36,39):Color.FromArgb(250,222,221);
            }
            if(!dark&&!SystemInformation.HighContrast)ApplyLightSurface(control);
            if(control is WorkspaceCard)((WorkspaceCard)control).Dark=dark;
            if(control is WorkspaceCombo)((WorkspaceCombo)control).Dark=dark;
            control.Invalidate();
            foreach (Control child in control.Controls) ApplyTheme(child, dark);
        }
        private bool VerifyLightSurfaces(Control control)
        {
            if(control is WorkspaceCard&&control.BackColor!=WorkspaceLight.Card)return false;
            if(control is WorkspacePathField&&control.BackColor!=WorkspaceLight.Field)return false;
            if(control is ComboBox&&control.BackColor!=WorkspaceLight.Field)return false;
            foreach(Control child in control.Controls)if(!VerifyLightSurfaces(child))return false;
            return true;
        }
        private static void ApplyLightSurface(Control control)
        {
            bool rail=Object.Equals(control.Tag,"sidebar"),card=Object.Equals(control.Tag,"card");
            control.BackColor=control is WorkspaceBrand?Color.Transparent:rail?WorkspaceLight.Rail:card?WorkspaceLight.Card:WorkspaceLight.Canvas;
            control.ForeColor=WorkspaceLight.Ink;
            if(control is TextBoxBase||control is ComboBox||control is WorkspacePathField)control.BackColor=WorkspaceLight.Field;
            if(control is FlowLayoutPanel&&control.Parent!=null)
            {
                if(Object.Equals(control.Parent.Tag,"card"))control.BackColor=WorkspaceLight.Card;
                else if(Object.Equals(control.Parent.Tag,"sidebar"))control.BackColor=WorkspaceLight.Rail;
            }
            if(control is Label)
            {
                control.BackColor=Color.Transparent;
                if(Object.Equals(control.Tag,"wordmark"))control.ForeColor=Color.FromArgb(33,91,75);
                if(Object.Equals(control.Tag,"muted"))control.ForeColor=WorkspaceLight.Muted;
                if(Object.Equals(control.Tag,"success-text"))control.ForeColor=WorkspaceLight.Success;
                if(Object.Equals(control.Tag,"warning-text"))control.ForeColor=WorkspaceLight.Warning;
                if(Object.Equals(control.Tag,"error-text"))control.ForeColor=WorkspaceLight.Error;
            }
            if(control is WorkspaceProgress){control.BackColor=WorkspaceLight.Rail;control.ForeColor=WorkspaceLight.Accent;}
            var button=control as Button;
            if(button==null)return;
            bool nav=Object.Equals(button.Tag,"nav")||Object.Equals(button.Tag,"nav-active");
            button.BackColor=WorkspaceLight.Card;button.FlatAppearance.BorderColor=WorkspaceLight.Border;
            if(nav)button.BackColor=Object.Equals(button.Tag,"nav-active")?WorkspaceLight.Selected:(button.Parent!=null&&Object.Equals(button.Parent.Tag,"sidebar")?WorkspaceLight.Rail:WorkspaceLight.Canvas);
            if(Object.Equals(button.Tag,"primary")){button.BackColor=WorkspaceLight.Accent;button.ForeColor=Color.White;button.FlatAppearance.BorderColor=WorkspaceLight.Accent;}
            if(Object.Equals(button.Tag,"attention")){button.ForeColor=WorkspaceLight.Warning;button.FlatAppearance.BorderColor=WorkspaceLight.Warning;}
            var wb=button as WorkspaceButton;
            if(wb==null||String.IsNullOrEmpty(wb.StatusTone))return;
            switch(wb.StatusTone)
            {
                case "success":wb.ForeColor=WorkspaceLight.Success;if(!nav)wb.BackColor=WorkspaceLight.SuccessSurface;break;
                case "warning":wb.ForeColor=WorkspaceLight.Warning;if(!nav)wb.BackColor=WorkspaceLight.WarningSurface;break;
                case "error":wb.ForeColor=WorkspaceLight.Error;if(!nav)wb.BackColor=WorkspaceLight.ErrorSurface;break;
                case "busy":wb.ForeColor=WorkspaceLight.Accent;if(!nav)wb.BackColor=WorkspaceLight.Selected;break;
                case "neutral":wb.ForeColor=WorkspaceLight.Muted;break;
            }
            if(!nav)wb.FlatAppearance.BorderColor=wb.StatusTone=="neutral"?WorkspaceLight.Border:wb.ForeColor;
        }
        private void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var combo=(ComboBox)sender;
            bool selected=(e.State & DrawItemState.Selected)!=0 && (e.State & DrawItemState.ComboBoxEdit)==0;
            bool light=theme.Text=="Light"&&!SystemInformation.HighContrast;
            Color bg=selected?(light?WorkspaceLight.Selected:SystemColors.Highlight):combo.BackColor;
            Color fg=selected?(light?WorkspaceLight.Ink:SystemColors.HighlightText):combo.ForeColor;
            using(var brush=new SolidBrush(bg)) e.Graphics.FillRectangle(brush,e.Bounds);
            if(e.Index>=0)
                TextRenderer.DrawText(e.Graphics,(combo==language?combo.GetItemText(combo.Items[e.Index]):L(combo.GetItemText(combo.Items[e.Index]))),e.Font,combo==mode?Rectangle.Inflate(e.Bounds,-7,0):e.Bounds,fg,
                    (combo==mode&&UiLanguage.IsRtl(uiLanguage)?TextFormatFlags.Right|TextFormatFlags.RightToLeft:TextFormatFlags.Left)|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }
        // WinINET policy changes do not always raise NetworkAddressChanged.
        // Observe only the local explicit proxy settings, and only while a
        // System-mode check/watch is active. The usual invalidation and full
        // validation still apply before any launch readiness can be restored.
        private bool HasSystemProxyWatch()
        {
            bool workspaceWatch=mode.Text=="System"&&
                (active!=null||codexState.Route!=null||claudeState.Route!=null||desktopVerifiedRoute!=null||claudeDesktopWatchedRoute!=null);
            // OpenBot owns a separate route selector; the workspace mode must not
            // suppress its System-route recovery when the other cards use Manual.
            return workspaceWatch||(!openBotManual.Checked&&(openBotWatchedRoute!=null||openBotOperation!=null||openBotInterruptedCheckDue!=Int64.MaxValue));
        }
        private bool ObserveSystemProxyChange()
        {
            if(offlineMode||closing||!HasSystemProxyWatch())
            {systemProxyStamp=null;return false;}
            long now=codexRefreshClock.ElapsedMilliseconds;
            if(now<nextSystemProxyObservation)return false;
            nextSystemProxyObservation=now+5000;
            string current;
            try
            {
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings",false))
                {
                    if(key==null)return false;
                    current=RouteProfile.ProxySettingsStamp(key.GetValue("ProxyEnable"),key.GetValue("ProxyServer",null,RegistryValueOptions.DoNotExpandEnvironmentNames));
                }
            }
            catch(Exception){return false;}
            if(current==null)return false;
            bool changed=systemProxyStamp!=null&&!String.Equals(systemProxyStamp,current,StringComparison.Ordinal);
            systemProxyStamp=current;
            if(changed)SignalChange();
            return changed;
        }
        private void NetworkChanged(object s, EventArgs e) { SignalChange(); }
        private void PowerChanged(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume || e.Mode == PowerModes.Suspend) SignalChange(); }
        private void SignalChange()
        {
            openBotGuard.Invalidate();openBotCatalogGuard.Invalidate();desktopGuard.Invalidate();codexState.Guard.Invalidate();claudeState.Guard.Invalidate();
            if(closing||!IsHandleCreated||Interlocked.Exchange(ref networkNotificationPending,1)!=0)return;
            try{BeginInvoke(new Action(delegate
            {
                Interlocked.Exchange(ref networkNotificationPending,0);
                if(closing||IsDisposed)return;
                RecheckAfterNetworkChange();
                Write("Windows reported a network or power change. Existing sessions were not stopped.");ResetUpdate();
            }));}
            catch(InvalidOperationException){Interlocked.Exchange(ref networkNotificationPending,0);}
        }
        // Preserve monitoring intent, not launch authorization. A new generation
        // checks the operating system's policy and cannot revive an earlier result.
        private void RecheckAfterNetworkChange()
        {
            RouteProfile cli=managedCliPreview&&codexRefreshDue!=Int64.MaxValue&&codexState.Auth&&(codexState.Doctor||codexRecoveryPending||codexRefresh!=null)&&
                !codexState.WebsiteWarning&&!codexState.DisconnectPending?codexState.Route:null;
            RouteProfile claude=claudeRefreshDue!=Int64.MaxValue&&claudeState.Auth&&!claudeState.WebsiteWarning&&!claudeState.DisconnectPending?claudeState.Route:null;
            string claudeExe=claudeState.Exe,claudeProject=claudeState.Folder,claudePath=claudeState.SearchPath;
            long claudeDue=claudeRecoveryPending?claudeRefreshDue:0;
            int claudeAttempts=claudeRecoveryAttempts;
            string exe=codexState.Exe,project=codexState.Folder,path=codexState.SearchPath;
            bool cliDoctorWasConfirmed=codexState.Doctor;
            long cliDue=codexRecoveryPending?codexRefreshDue:0;
            int cliAttempts=codexRecoveryAttempts;
            RouteProfile desktopRoute=managedCliPreview&&!codexDesktopMonitoringStopped&&desktopRefreshDue!=Int64.MaxValue&&
                DesktopActivation.IsSupportedId(desktopRegistration)?desktopVerifiedRoute:null;
            string id=desktopRegistration;
            long desktopDue=desktopRecoveryPending?desktopRefreshDue:0;
            int desktopAttempts=desktopRecoveryAttempts;
            // The queue contains explicit checks only, never interactive launches.
            // Restart an in-flight read-only explicit check before its successors.
            // Do not reissue repairs, app launches, or an explicit cancellation.
            var queuedChecks=connectionQueue.ToList();
            var replay=new HashSet<CheckTarget>(reconnectReadOnlyChecks);
            if(explicitCheckTarget.HasValue&&explicitCheckOperation!=null&&
                (ReferenceEquals(explicitCheckOperation,active)||ReferenceEquals(explicitCheckOperation,claudeDesktopInventoryOperation))&&
                !explicitCheckOperation.IsCancellationRequested)
            {
                var interrupted=explicitCheckTarget.Value;
                queuedChecks.Remove(interrupted);queuedChecks.Insert(0,interrupted);
                replay.Add(interrupted);
            }
            Invalidate("Network or power state changed. Recheck.");
            if(queuedChecks.Count>0)
            {
                connectionQueue.AddRange(queuedChecks);
                reconnectReadOnlyChecks.UnionWith(replay);
                queueNetworkSettleUntil=codexRefreshClock.ElapsedMilliseconds+10000;
            }
            if(cli!=null&&exe!=null&&project!=null)
            {
                codexState.Route=cli;codexState.Exe=exe;codexState.Folder=project;codexState.SearchPath=path;
                codexState.Auth=true;codexState.Doctor=cliDoctorWasConfirmed; // Prior prerequisites only: Guard remains revoked.
                codexState.Status="Connection not verified";
                codexRecoveryPending=true;codexRecoveryAttempts=cliAttempts;
                codexRefreshDue=RouteSessionGuard.AfterNetworkChangeDue(codexRefreshClock.ElapsedMilliseconds,cliDue,cliDue>0);
            }
            if(claude!=null&&claudeExe!=null&&claudeProject!=null)
            {
                claudeState.Route=claude;claudeState.Exe=claudeExe;claudeState.Folder=claudeProject;claudeState.SearchPath=claudePath;
                claudeState.Auth=true;claudeState.Status="Connection not verified";
                claudeRecoveryPending=true;claudeRecoveryAttempts=claudeAttempts;
                claudeRefreshDue=RouteSessionGuard.AfterNetworkChangeDue(claudeRefreshClock.ElapsedMilliseconds,claudeDue,claudeDue>0);
            }
            if(!claudeDesktopMonitoringStopped&&claudeDesktopWatchedRoute!=null)
                claudeDesktopRefreshDue=RouteSessionGuard.AfterNetworkChangeDue(claudeDesktopRefreshClock.ElapsedMilliseconds,claudeDesktopRefreshDue,claudeDesktopRecoveryAttempts>0);
            if(desktopRoute!=null)
            {
                desktopVerifiedRoute=desktopRoute;desktopRegistration=id;desktopTone="warning";desktopEvidence="Connection not verified";
                desktopRecoveryPending=true;desktopRecoveryAttempts=desktopAttempts;
                desktopRefreshDue=RouteSessionGuard.AfterNetworkChangeDue(desktopRefreshClock.ElapsedMilliseconds,desktopDue,desktopDue>0);
            }
            // Invalidation also needs to refresh the visible actions in an opted-out
            // window with no armed observer. Never leave a stale enabled Open button.
            RenderUpdate();
        }
        private void BeginActivity(string client,bool cli,string step)
        {
            activityClient=client;activityRunning=true;activityIsCli=cli;
            activityOwner.Text=client=="codex"?"Codex CLI":client=="claude"?"Claude Code":"Codex Desktop";
            activityClock.Restart();activityLastHeartbeat=0;activityProgress.Visible=true;homeActivityRow.Visible=progress.Visible=true;
            SetActivityProgress(0,6,!cli);
            if(!offlineMode)activityAnimation.Start();
            SetActivityStep(step);RenderActivityClock();
        }
        private void SetActivityStep(string step)
        {
            if(!activityRunning||closing)return;
            activityStep.Text=step;
            SyncActivityProgress();
            activityLastHeartbeat=activityClock.ElapsedMilliseconds;
            WriteActivity(step);
        }
        private void SetActivityProgress(int value,int total,bool indeterminate)
        {
            activityProgress.Value=Math.Max(0,Math.Min(total,value));activityProgress.Maximum=Math.Max(1,total);activityProgress.Indeterminate=indeterminate;
            SyncActivityProgress();
        }
        private void SyncActivityProgress()
        {
            progress.Value=activityProgress.Value;progress.Maximum=activityProgress.Maximum;progress.Indeterminate=activityProgress.Indeterminate;
            progress.AnimationMilliseconds=activityProgress.AnimationMilliseconds=activityClock.ElapsedMilliseconds;
            string step; if(!sourceText.TryGetValue(activityStep,out step))step=activityStep.Text;
            string owner=activityClient=="codex"?"Codex CLI":activityClient=="claude"?"Claude Code":"Codex Desktop";
            string caption=owner+" • "+step+" • "+activityElapsed.Text;
            // Independent text runs prevent RTL reordering of the tool name and elapsed time.
            string prior;if(!sourceText.TryGetValue(homeActivity,out prior)||prior!=step)homeActivity.Text=step;
            if(!sourceText.TryGetValue(homeActivityOwner,out prior)||prior!=owner)homeActivityOwner.Text=owner;
            homeActivityOwner.Visible=step.IndexOf(owner,StringComparison.OrdinalIgnoreCase)<0;
            if(homeActivityElapsed.Text!=activityElapsed.Text)homeActivityElapsed.Text=activityElapsed.Text;
            progress.AccessibleDescription=activityProgress.AccessibleDescription=L(caption);
            progress.Invalidate();activityProgress.Invalidate();SyncHomeProgress();
        }
        private void RenderActivityClock()
        {
            var elapsed=activityClock.Elapsed;
            string value=((int)elapsed.TotalMinutes).ToString("00")+":"+elapsed.Seconds.ToString("00");
            if(activityElapsed.Text!=value)activityElapsed.Text=value;
            if(activityRunning)SyncActivityProgress();else if(claudeDesktopInventoryOperation!=null)SyncHomeProgress();
            if(activityRunning&&activityClock.ElapsedMilliseconds-activityLastHeartbeat>=10000)
            {
                activityLastHeartbeat=activityClock.ElapsedMilliseconds;
                WriteActivity("Operation still running; elapsed "+value+". No completion assumed.");
            }
        }
        private void EndActivity(string result)
        {
            if(!activityRunning)return;
            activityClock.Stop();activityRunning=false;activityAnimation.Stop();activityProgress.Visible=progress.Visible=homeActivityRow.Visible=false;
            if(closing)return;
            SyncHomeProgress();
            activityStep.Text=result;RenderActivityClock();
            WriteActivity(result);WriteActivity("Elapsed: "+activityElapsed.Text);
        }
        private void WriteActivity(string line)
        {
            if(String.IsNullOrEmpty(line))return;
            Write(activityClient!=null&&!line.StartsWith("[",StringComparison.Ordinal)?"["+activityClient+"] "+line:line);
        }
        private void SyncLogRail()
        {
            if(closing||IsDisposed||log.IsDisposed||logRail.IsDisposed)return;
            logRail.Configure(log.ScrollOffset,log.ScrollRange,log.ClientSize.Height);
        }
        private void Write(string line)
        {
            // Bounded in-memory diagnostic history; retain recent interruption evidence.
            if(closing||IsDisposed)return;
            if(line==null)return;
            if(line.Length>2048)line=line.Substring(0,2048);
            int previousOffset=log.ScrollOffset,previousStart=log.SelectionStart,previousLength=log.SelectionLength,removed=0;
            bool follow=previousLength==0&&previousOffset>=Math.Max(0,log.ScrollRange-2*log.Font.Height);
            if(log.TextLength>48000)
            {
                string old=log.Text;
                int cut=old.IndexOf('\n',old.Length-24000);
                removed=cut>=0?cut+1:old.Length-24000;
                log.Select(0,removed);
                log.SelectedText="";
            }
            log.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+line+Environment.NewLine);
            if(follow){log.SelectionStart=log.TextLength;log.ScrollToCaret();}
            else
            {
                int start=Math.Min(log.TextLength,Math.Max(0,previousStart-removed)),end=Math.Max(start,previousStart+previousLength-removed);
                log.Select(start,Math.Min(log.TextLength-start,end-start));
                log.SetScrollOffset(removed>0?0:previousOffset);
            }
            SyncLogRail();
        }
        private void CancelCurrentCheck()
        {
            if(active==null||active.IsCancellationRequested)return;
            active.Cancel();
            if(installingClaude){SetActivityStep("Cancelling Claude Code installation; checking outcome before another attempt.");}
            else if(!desktopChecking&&!updating){var owner=runningCliCheck??CurrentCheck;owner.Reset();SetCheckStatus(owner,"Check cancelled or invalidated. Verify again.");Stage(0,"Cancelled",owner);}
            Write("Cancellation requested. Other tool results and existing sessions retained.");
            RenderUpdate();
        }
        private void Invalidate(string reason,bool cancelOperation=true)
        {
            connectionQueue.Clear();reconnectReadOnlyChecks.Clear();queueNetworkSettleUntil=0;
            explicitCheckTarget=null;explicitCheckOperation=null;
            if(reason=="Network or power state changed. Recheck.")ResetOpenBot(true);
            if(reason=="Route changed."||reason=="Proxy changed.")ClearClaudeDesktopWatch();
            if(reason=="Route changed."||reason=="Proxy changed."||reason=="Network or power state changed. Recheck."){if(claudeDesktopInventoryOperation!=null)claudeDesktopInventoryOperation.Cancel();claudeDesktopGuard.Invalidate();claudeDesktopVerifiedId=null;claudeDesktopTone="neutral";claudeDesktopInventoryEvidence="Connection not verified";StopDesktopRefresh();desktopRecoveryPending=false;desktopRecoveryAttempts=0;desktopRefreshDue=Int64.MaxValue;desktopGuard.Invalidate();desktopVerifiedRoute=null;desktopRegistration=null;desktopTone="neutral";desktopRepairSuggested=false;desktopEvidence="Desktop found; connection not verified.";desktopLaunchEvidence=null;}
            StopCodexRefresh();StopClaudeRefresh();
            codexState.Reset();claudeState.Reset(); launch.Enabled = false;desktop.Enabled=DesktopCanOpen();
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
        // claude.ai is the optional web sign-in surface, not the model API host.
        // An origin HTTP 403 there is advisory only after api.anthropic.com passed.
        // Proxy denial, TLS failure, rate limiting and explicit access restrictions remain blocking.
        private static bool IsAdvisoryClaudeWebsiteFailure(bool apiReachable,Uri endpoint,HttpsProbe result)
        {
            return apiReachable&&endpoint!=null&&endpoint.Scheme=="https"&&endpoint.Host=="claude.ai"&&endpoint.AbsolutePath=="/"&&
                result!=null&&result.Status==403&&result.ExitCode==0&&(result.ConnectStatus==0||result.ConnectStatus==200);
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
        private void OpenClientFromHome(int index,Action<bool> scanOverride,Action launchOverride)
        {
            if(!CanOpenCli(index==0?codexState:claudeState))return;
            tool.SelectedIndex=index;
            // Do not turn Open into a new connection attempt if readiness has expired.
            if(!CanOpenCli(CurrentCheck)){RenderUpdate();return;}
            if(launchOverride!=null)launchOverride();else Launch();
        }
        private enum CheckTarget { CodexCli, CodexDesktop, ClaudeCli, ClaudeDesktop }
        private readonly List<CheckTarget> connectionQueue=new List<CheckTarget>();
        private readonly HashSet<CheckTarget> reconnectReadOnlyChecks=new HashSet<CheckTarget>();
        private CheckTarget? explicitCheckTarget;
        private CancellationTokenSource explicitCheckOperation;
        private long queueNetworkSettleUntil;
        private ClientCheck runningCliCheck;
        private CheckTarget SelectedCheck {get{return CurrentCheck==codexState?CheckTarget.CodexCli:CheckTarget.ClaudeCli;}}
        // OpenBot has no CLI selection. Keep the previous CLI state intact for checks already in flight.
        private void SelectProvider(int index)
        {
            if(!CanSwitchProvider()||(index==2&&active!=null))return;
            if(index!=2&&openBotSelected&&(openBotOperation!=null||openBotInterruptedCheckDue!=Int64.MaxValue))ResetOpenBot();
            openBotSelected=index==2;
            if(openBotSelected){nextOpenBotPresence=0;ObserveOpenBotProcess();}
            if(!openBotSelected)tool.SelectedIndex=index;
            RenderUpdate();
        }

        private string OpenBotSelectedMode(){return openBotManual.Checked?"Manual":"System";}

        private void OpenBotRouteEdited()
        {
            if(restoringOpenBotRoute)return;
            ResetOpenBot();RenderWorkspaceState();
        }

        private void RestoreOpenBotRoute()
        {
            restoringOpenBotRoute=true;
            try
            {
                var setting=OpenBotRoutePreferences.Load(OpenBotRoutePreferences.DefaultPath());
                if(setting!=null){openBotProxy.Text=setting.Proxy;openBotManual.Checked=setting.Mode=="Manual";openBotExecutable=setting.ExecutableOverride;}
            }
            catch(Exception){openBotManual.Checked=false;openBotProxy.Clear();openBotExecutable="";Write("[openbot] Saved route unreadable; Windows route selected.");}
            finally{restoringOpenBotRoute=false;}
        }

        private void ResetOpenBot(bool preserveNetworkWatch=false)
        {
            if(!preserveNetworkWatch)openBotInterruptedCheckDue=Int64.MaxValue;
            // Keep only an explicit HTTPS connection check, never an Open or
            // catalog command. User cancellation is not a request to resume.
            else if(openBotInterruptedCheckDue!=Int64.MaxValue||
                (openBotConnectionCheckInFlight&&openBotOperation!=null&&!openBotOperation.IsCancellationRequested))
                openBotInterruptedCheckDue=openBotPresenceClock.ElapsedMilliseconds+10000;
            if(openBotHeartbeat!=null)openBotHeartbeat.Cancel();
            if(!preserveNetworkWatch||openBotWatchedRoute==null)
            {
                openBotWatchedRoute=null;openBotHeartbeatFailures=0;
                nextOpenBotHeartbeat=openBotPresenceClock.ElapsedMilliseconds+10000;
            }
            else nextOpenBotHeartbeat=RouteSessionGuard.AfterNetworkChangeDue(openBotPresenceClock.ElapsedMilliseconds,nextOpenBotHeartbeat,openBotHeartbeatFailures>0);
            openBotGuard.Invalidate();openBotCatalogGuard.Invalidate();
            openBotCatalogTone="neutral";openBotCatalogEvidence="Not checked";
            if(openBotOperation!=null)openBotOperation.Cancel();
            openBotRoute=null;openBotNetworkVerifiedAt=-1;openBotTone="neutral";openBotEvidence="Not checked";
            if(openBotInterruptedCheckDue!=Int64.MaxValue)
                SetOpenBotOutcome(false,"warning","Connection not verified");
        }

        private bool ResumeInterruptedOpenBotCheck()
        {
            if(openBotInterruptedCheckDue==Int64.MaxValue)return false;
            if(offlineMode||!openBotSelected||closing||updating||openBotOperation!=null||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||
                openBotPresenceClock.ElapsedMilliseconds<openBotInterruptedCheckDue)return true;
            openBotInterruptedCheckDue=Int64.MaxValue;
            if(ValidRouteInput(OpenBotSelectedMode(),openBotProxy.Text))
            {
                Write("[openbot] Repeating connection check interrupted by a network change. No app will open.");
                CheckOpenBot(false,false,true);
            }
            return true;
        }

        private void ObserveOpenBotProcess()
        {
            if(offlineMode||closing||!openBotSelected||openBotOperation!=null||openBotPresenceClock.ElapsedMilliseconds<nextOpenBotPresence)return;
            nextOpenBotPresence=openBotPresenceClock.ElapsedMilliseconds+10000;
            bool running;
            if(!OpenBotDesktop.TryObserve(openBotExecutable,out running)||running==openBotRunning)return;
            openBotRunning=running;
            if(!running&&openBotEvidence.StartsWith("OpenBot launch requested.",StringComparison.Ordinal))ResetOpenBot();
            RenderWorkspaceState();
        }

        // A card switch is a presentation change, not a request to stop watching a confirmed route.
        private async void MaintainOpenBotReadiness()
        {
            if(offlineMode||closing||updating||openBotWatchedRoute==null||
                openBotOperation!=null||openBotHeartbeat!=null||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||
                openBotPresenceClock.ElapsedMilliseconds<nextOpenBotHeartbeat)return;

            RouteProfile expected=openBotWatchedRoute;
            string selectedMode=OpenBotSelectedMode(),manual=openBotProxy.Text;
            long generation;
            bool renewing=openBotGuard.TryCaptureFresh(out generation);
            if(!renewing)generation=openBotGuard.Begin();
            var operation=new CancellationTokenSource();
            openBotHeartbeat=operation;
            bool healthy=false,routeChanged=false,definitiveFailure=false;
            try
            {
                RouteProfile checkedRoute=null;
                HttpsProbe result=await Task.Run(()=>OpenBotDesktop.RefreshServiceNetwork(selectedMode,manual,expected,!renewing,operation.Token,out checkedRoute));
                operation.Token.ThrowIfCancellationRequested();
                if(closing||IsDisposed||updating||openBotOperation!=null||
                    !ReferenceEquals(expected,openBotWatchedRoute)||
                    Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                routeChanged=result==null;
                definitiveFailure=result!=null&&!OpenBotDesktop.ServiceReady(result)&&!result.MayObserveSameRoute;
                if(OpenBotDesktop.ServiceReady(result))
                {
                    healthy=renewing?openBotGuard.TryRenew(generation):openBotGuard.TryComplete(generation);
                    if(healthy)
                    {
                        openBotRoute=checkedRoute;openBotNetworkVerifiedAt=openBotPresenceClock.ElapsedMilliseconds;
                        SetOpenBotOutcome(false,"success",openBotRunning?"OpenBot is running. • Network checks passed • Model access not tested":
                            "Installed • "+selectedMode+" route • Network checks passed • Model access not tested");
                    }
                }
            }
            catch(OperationCanceledException){}
            catch(Exception){}
            finally
            {
                bool relevant=!operation.IsCancellationRequested&&!closing&&!IsDisposed&&!updating&&
                    openBotOperation==null&&ReferenceEquals(expected,openBotWatchedRoute);
                if(relevant&&definitiveFailure)
                {
                    openBotWatchedRoute=null;openBotGuard.TryRevoke(generation);
                    openBotRoute=null;openBotNetworkVerifiedAt=-1;
                    SetOpenBotOutcome(false,"warning","Connection not verified");
                }
                else if(relevant&&routeChanged)
                {
                    // The selected route has not been edited; wait for the last verified
                    // route to return. Never check/authorize an unexpected replacement.
                    openBotHeartbeatFailures=RouteSessionGuard.AdvanceRecoveryAttempt(openBotHeartbeatFailures);
                    openBotGuard.TryRevoke(generation);openBotRoute=null;openBotNetworkVerifiedAt=-1;
                    SetOpenBotOutcome(false,"warning","Connection not verified");
                }
                else if(relevant&&!healthy)
                {
                    openBotHeartbeatFailures=RouteSessionGuard.AdvanceRecoveryAttempt(openBotHeartbeatFailures);
                    // One transient timeout may not clear an unexpired receipt; it never extends it.
                    if(!renewing||openBotHeartbeatFailures>=2||!openBotGuard.IsFresh())
                    {
                        openBotGuard.TryRevoke(generation);
                        openBotRoute=null;openBotNetworkVerifiedAt=-1;
                        SetOpenBotOutcome(false,"warning","Connection not verified");
                    }
                }
                else if(relevant)
                {
                    openBotWatchedRoute=openBotRoute;
                    if(!renewing||openBotHeartbeatFailures>0)
                        Write("[openbot] Automatic HTTPS recheck passed; model access not tested.");
                    openBotHeartbeatFailures=0;
                }
                if(relevant)
                {
                    // An obsolete heartbeat must not override a settle deadline
                    // just installed by a network event or an explicit route edit.
                    nextOpenBotHeartbeat=openBotPresenceClock.ElapsedMilliseconds+
                        (healthy?OpenBotHeartbeatIntervalMilliseconds:RouteSessionGuard.ReadinessRetryDelayMilliseconds(openBotHeartbeatFailures));
                    if(!healthy&&openBotHeartbeatFailures==1&&!definitiveFailure)
                        Write("[openbot] HTTPS readiness unconfirmed; automatic recheck scheduled. No app was stopped.");
                }
                openBotHeartbeat=null;operation.Dispose();
                if(relevant&&!IsDisposed)RenderWorkspaceState();
            }
        }

        private string OpenBotVisibleEvidence()
        {
            return openBotRunning&&(openBotEvidence=="Not checked"||openBotEvidence.StartsWith("OpenBot launch requested.",StringComparison.Ordinal))
                ?"OpenBot is running. • Model access not tested":openBotEvidence;
        }

        private void RenderOpenBotInventory()
        {
            string state=OpenBotVisibleEvidence();
            if(state=="Not checked"&&openBotExecutable.Length!=0)state="Selected OpenBot executable is not verified.";
            else if(state=="Not checked"&&currentPage=="Clients"&&!offlineMode)
                state=OpenBotDesktop.Installed()?"Installed • sign-in and service access not verified":"Not found • review official setup";
            SetToolState(openBotClientState,openBotOperation!=null?"busy":openBotTone,state);
        }

        private void RenderOpenBot()
        {
            bool busy=openBotOperation!=null;
            bool catalogBusy=busy&&openBotCheckingCatalog,mainBusy=busy&&!openBotCheckingCatalog;
            bool available=!closing&&!offlineMode&&!updating&&ValidRouteInput(OpenBotSelectedMode(),openBotProxy.Text)
                &&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0;
            chooseOpenBot.SelectedClient=openBotSelected;
            chooseOpenBot.AccessibleDescription=L(openBotSelected?"Selected tool":"Select this tool");
            chooseOpenBot.Invalidate();
            openBotProgressRow.Visible=openBotProgressBar.Visible=openBotSelected&&mainBusy;
            openBotDiagnosticProgressRow.Visible=openBotDiagnosticBar.Visible=openBotSelected&&catalogBusy;
            openBotActions.Visible=openBotSelected;
            openBotDiagnostics.Visible=openBotSelected;
            clientDiagnostics.Visible=clientSummary.Visible=projectPanel.Visible=!openBotSelected;
            openBotProjectPanel.Visible=openBotSelected;
            openBotProjectBrowse.Enabled=!busy&&!closing&&!updating&&!offlineMode;
            openBotFolder.RightToLeft=RightToLeft.No;
            if(openBotSettings!=null)openBotSettings.Visible=openBotSelected&&settingsSection=="Connection";
            openBotCatalog.Enabled=busy?catalogBusy&&!openBotOperation.IsCancellationRequested:available;
            openBotManual.Enabled=!busy;
            openBotBrowse.Enabled=!busy&&!offlineMode;
            openBotDefault.Enabled=!busy&&openBotExecutable.Length!=0;
            openBotProxy.Visible=openBotManual.Checked;
            openBotProxy.Enabled=!busy&&openBotManual.Checked;
            openBotCheck.Enabled=busy?mainBusy&&!managedCliPreview&&!openBotOperation.IsCancellationRequested:available;
            bool waitingToRetry=openBotInterruptedCheckDue!=Int64.MaxValue;
            openBotCancel.Enabled=managedCliPreview&&(waitingToRetry||(mainBusy&&!openBotOperation.IsCancellationRequested)||(!busy&&openBotWatchedRoute!=null));
            openBotCancel.Text=!busy&&(openBotWatchedRoute!=null||waitingToRetry)?"Stop Desktop monitoring":"Cancel";
            openBotOpen.Enabled=!busy&&available;
            openBotOpen.AccessibleName="OpenBot — "+L("Open selected client");
            string tone=mainBusy?"busy":openBotTone;
            // An action is not an indicator. A stale/failed preflight must not imply the running app disconnected.
            bool verified=openBotGuard.IsFresh()&&OpenBotNetworkReceiptFresh(openBotNetworkVerifiedAt,openBotPresenceClock.ElapsedMilliseconds);
            string caption=OpenBotCheckCaption(mainBusy,managedCliPreview,verified,tone,openBotEvidence);
            SetStatusButton(openBotCheck,verified?"success":tone=="success"?"neutral":tone,caption,"OpenBot");
            string catalogTone=catalogBusy?"busy":openBotCatalogTone;
            SetStatusButton(openBotCatalog,catalogTone,catalogBusy?"Cancel":"OpenRouter","OpenBot");
            openBotCatalog.AccessibleDescription=L(catalogBusy?"Cancel":"Check OpenRouter HTTPS");
            SetToolState(openBotCatalogState,catalogTone,"OpenRouter • "+openBotCatalogEvidence);
            openBotCheck.AccessibleDescription=L(caption);
            RenderOpenBotInventory();
            string homeEvidence=openBotRunning?"OpenBot is running.":OpenBotVisibleEvidence();
            if(verified&&openBotRunning)homeEvidence="Network checks passed • "+homeEvidence;
            if(openBotRunning&&(tone=="warning"||tone=="error"))homeEvidence+=" • "+openBotEvidence;
            SetToolState(openBotState,tone=="warning"||tone=="error"?tone:verified?"success":tone=="success"?"neutral":tone,homeEvidence);
            SetToolState(openBotDetails,tone,OpenBotVisibleEvidence());
            if(openBotSelected)connectionTone=tone;
        }

        private static string OpenBotCheckCaption(bool busy,bool separateCancel,bool verified,string tone,string evidence)
        {
            if(busy)return separateCancel?"Connecting…":"Cancel";
            if(verified)return "Network connected";
            if(evidence=="Cancelled")return "Check connection";
            if(tone=="warning")return "Not verified";
            if(tone=="error")return "Connection failed";
            return "Check connection";
        }

        private static bool OpenBotNetworkReceiptFresh(long at,long now)
        {return at>=0&&now>=at&&now-at<OpenBotNetworkReceiptMilliseconds;}

        private async void CheckOpenBot(bool launchApp,bool catalog=false,bool resumedConnectionCheck=false)
        {
            catalog=catalog&&!launchApp;
            if(openBotOperation!=null)
            {
                if(!launchApp&&catalog==openBotCheckingCatalog){openBotOperation.Cancel();RenderWorkspaceState();}
                return;
            }
            if(offlineMode||closing||updating||!openBotSelected||!ValidRouteInput(OpenBotSelectedMode(),openBotProxy.Text)||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
            if(!catalog)openBotInterruptedCheckDue=Int64.MaxValue;
            if(!catalog&&openBotHeartbeat!=null)openBotHeartbeat.Cancel();
            if(!catalog&&!launchApp)openBotWatchedRoute=null;
            RouteProfile previousRoute=openBotGuard.IsFresh()&&OpenBotNetworkReceiptFresh(openBotNetworkVerifiedAt,openBotPresenceClock.ElapsedMilliseconds)?openBotRoute:null;
            RouteProfile expected=launchApp?previousRoute:null;
            long priorNetworkReceipt=previousRoute!=null?openBotNetworkVerifiedAt:-1;
            string priorTone=catalog?openBotCatalogTone:openBotTone;
            string priorEvidence=catalog?openBotCatalogEvidence:openBotEvidence;
            bool priorCatalogVerified=catalog&&openBotCatalogGuard.IsFresh()&&priorTone=="success";
            string selectedMode=OpenBotSelectedMode(),manual=openBotProxy.Text,selectedPath=openBotExecutable;
            var operation=new CancellationTokenSource();
            openBotOperation=operation;openBotCheckingCatalog=catalog;openBotConnectionCheckInFlight=!launchApp&&!catalog;
            ShowOpenBotCheckStep(catalog,OpenBotCheckStep.FindInstallation,true);
            openBotProgressClock.Restart();UpdateOpenBotProgressFrame();openBotAnimation.Start();
            RouteSessionGuard guard=catalog?openBotCatalogGuard:openBotGuard;
            long generation=guard.Begin();
            if(!catalog){openBotRoute=null;openBotNetworkVerifiedAt=-1;}
            SetOpenBotOutcome(catalog,"neutral","Not checked");
            bool catalogVerified=false;
            try
            {
                RenderWorkspaceState();
                Write("[openbot] Checking desktop publisher and "+selectedMode+" route"+(catalog?" + OpenRouter public catalog.":"."));
                CancellationToken token=operation.Token;
                var reporter=new Progress<OpenBotCheckStep>(delegate(OpenBotCheckStep stage)
                {
                    if(!closing&&!IsDisposed&&ReferenceEquals(openBotOperation,operation)&&!token.IsCancellationRequested)
                        ShowOpenBotCheckStep(catalog,stage);
                });
                var probe=Task.Run(()=>OpenBotDesktop.Check(selectedMode,manual,catalog,expected,token,selectedPath,!launchApp,!launchApp&&!catalog,reporter,resumedConnectionCheck));
                using(var check=await AwaitOpenBotCheck(probe,token,45000))
                {
                    token.ThrowIfCancellationRequested();
                    if(closing||IsDisposed||updating||!openBotSelected||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||
                        !guard.TryComplete(generation))throw new OperationCanceledException();
                    if(check.Network!=null)Write("[openbot] "+(catalog?"OpenRouter":"OpenBot HTTPS")+": "+check.Network.Detail);
                    if(catalog)
                    {
                        catalogVerified=check.Route!=null&&OpenBotDesktop.CatalogReady(check.Network);
                        if(catalogVerified)ShowOpenBotCheckStep(true,OpenBotCheckStep.Complete);
                        SetOpenBotOutcome(true,catalogVerified?"success":"warning",catalogVerified?"OpenRouter catalog reachable":"Connection not verified");
                    }
                    else if(check.Route==null)
                    {
                        if(!launchApp&&check.RetryRoute!=null)
                        {
                            openBotWatchedRoute=check.RetryRoute;openBotHeartbeatFailures=1;
                            nextOpenBotHeartbeat=openBotPresenceClock.ElapsedMilliseconds+RouteSessionGuard.ReadinessRetryDelayMilliseconds(1);
                            SetOpenBotOutcome(false,"warning","Connection not verified");
                            Write("[openbot] Initial transport unavailable; same-route recovery scheduled. No app opened.");
                            return;
                        }
                        if(check.Failure==OpenBotDesktop.Existing&&expected!=null&&OpenBotNetworkReceiptFresh(priorNetworkReceipt,openBotPresenceClock.ElapsedMilliseconds))
                        {openBotRoute=expected;openBotNetworkVerifiedAt=priorNetworkReceipt;}
                        SetOpenBotOutcome(false,check.Failure==OpenBotDesktop.Existing||check.Failure==RouteProfile.InterruptedRouteNeedsConfirmation?"warning":"error",check.Failure??"OpenBot • Connection failed");
                    }
                    else if(launchApp)
                    {
                        bool started=check.Start(token);
                        if(started)
                        {
                            ShowOpenBotCheckStep(false,OpenBotCheckStep.Complete);
                            openBotRoute=check.Route;nextOpenBotPresence=0;
                            openBotWatchedRoute=check.Route;openBotHeartbeatFailures=0;
                            nextOpenBotHeartbeat=expected==null?openBotPresenceClock.ElapsedMilliseconds:
                                openBotPresenceClock.ElapsedMilliseconds+OpenBotHeartbeatIntervalMilliseconds;
                            if(expected!=null&&expected.SameRoute(check.Route)&&OpenBotNetworkReceiptFresh(priorNetworkReceipt,openBotPresenceClock.ElapsedMilliseconds))
                                openBotNetworkVerifiedAt=priorNetworkReceipt;
                        }
                        SetOpenBotOutcome(false,started?"success":"warning",started?"OpenBot launch requested. • Model access not tested":OpenBotDesktop.Existing);
                    }
                    else
                    {
                        ShowOpenBotCheckStep(false,OpenBotCheckStep.Complete);
                        openBotRoute=check.Route;openBotNetworkVerifiedAt=check.Network==null?-1:openBotPresenceClock.ElapsedMilliseconds;
                        if(OpenBotDesktop.ServiceReady(check.Network))
                        {
                            openBotWatchedRoute=check.Route;openBotHeartbeatFailures=0;
                            nextOpenBotHeartbeat=openBotNetworkVerifiedAt+OpenBotHeartbeatIntervalMilliseconds;
                        }
                        SetOpenBotOutcome(false,"success","Installed • "+selectedMode+" route • Network checks passed • Model access not tested");
                    }
                }
            }
            catch(OperationCanceledException)
            {
                // A notification can invalidate the receipt before the queued
                // UI callback runs. Preserve the same check in either order.
                if(!closing&&!updating&&openBotSelected&&openBotConnectionCheckInFlight&&
                    !operation.IsCancellationRequested&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)
                    openBotInterruptedCheckDue=openBotPresenceClock.ElapsedMilliseconds+10000;
                // Explicit stop is not a failed connection and does not authorize stale routes.
                bool keep=(!closing&&!updating&&openBotSelected&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0)&&
                    (catalog?priorCatalogVerified:previousRoute!=null&&OpenBotNetworkReceiptFresh(priorNetworkReceipt,openBotPresenceClock.ElapsedMilliseconds))&&guard.TryComplete(generation);
                if(keep)
                {
                    if(catalog)catalogVerified=true;
                    else {openBotRoute=previousRoute;openBotNetworkVerifiedAt=priorNetworkReceipt;}
                    SetOpenBotOutcome(catalog,priorTone,priorEvidence);
                }
                else if(!catalog&&openBotInterruptedCheckDue!=Int64.MaxValue)
                    SetOpenBotOutcome(false,"warning","Connection not verified");
                else SetOpenBotOutcome(catalog,"neutral","Not checked");
                if(!closing&&!IsDisposed)Write(!catalog&&openBotInterruptedCheckDue!=Int64.MaxValue?
                    "[openbot] Network changed during connection check; retry queued. No app was stopped.":
                    "[openbot] Check cancelled; no app process was stopped.");
            }
            catch(TimeoutException){operation.Cancel();SetOpenBotOutcome(catalog,"warning","Network request timed out. Review diagnostic details.");}
            catch(Exception){SetOpenBotOutcome(catalog,"error","Check failed. Verify the selected route and tool.");}
            finally
            {
                if(catalog?!catalogVerified:openBotRoute==null)guard.Invalidate();
                openBotOperation=null;openBotCheckingCatalog=false;openBotConnectionCheckInFlight=false;openBotAnimation.Stop();openBotProgressClock.Stop();operation.Dispose();
                if(!closing&&!IsDisposed){Write("[openbot] "+(catalog?"OpenRouter • "+openBotCatalogEvidence:openBotEvidence));RenderWorkspaceState();}
            }
        }

        private void SetOpenBotOutcome(bool catalog,string tone,string evidence)
        {
            if(catalog){openBotCatalogTone=tone;openBotCatalogEvidence=evidence;}
            else{openBotTone=tone;openBotEvidence=evidence;}
        }

        private static async Task<OpenBotDesktop> AwaitOpenBotCheck(Task<OpenBotDesktop> probe,CancellationToken token,int timeoutMilliseconds)
        {
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                if(await Task.WhenAny(probe,Task.Delay(timeoutMilliseconds,deadline.Token)).ConfigureAwait(false)==probe)
                {
                    deadline.Cancel();
                    return await probe.ConfigureAwait(false);
                }
                // Late success must only release its file handle, never launch or update the UI.
                var cleanup=probe.ContinueWith(t=>
                {
                    if(t.Status==TaskStatus.RanToCompletion&&t.Result!=null)t.Result.Dispose();
                    else if(t.IsFaulted)GC.KeepAlive(t.Exception);
                },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
                GC.KeepAlive(cleanup);
                token.ThrowIfCancellationRequested();
                throw new TimeoutException();
            }
        }

        private bool CanSwitchProvider()
        {return !updating&&!launchPending&&(active==null||installingClaude||desktopChecking||runningCliCheck!=null);}
        private bool ConnectionWorkerBusy()
        {return active!=null||updating||launchPending||claudeDesktopInventoryOperation!=null||updateCheck!=null||codexRefresh!=null||claudeRefresh!=null||desktopRefresh!=null;}
        private bool CanRequestCheck(CheckTarget target)
        {
            if(closing||updating||launchPending||connectionQueue.Contains(target))return false;
            bool desktopRoute=mode.Text=="System"||mode.Text=="Direct";
            switch(target)
            {
                case CheckTarget.CodexDesktop:return desktopRoute&&!desktopChecking&&(desktopActivationPending==null||desktopActivationPending.IsCompleted);
                case CheckTarget.ClaudeDesktop:return ((managedCliPreview&&!offlineMode)||queuedCheckFixture!=null)&&claudeDesktopInventoryOperation==null&&claudeDesktopActivationPending==null;
                default:
                    var client=target==CheckTarget.CodexCli?codexState:claudeState;
                    return ValidRouteInput(mode.Text,proxy.Text)&&!client.DisconnectPending&&runningCliCheck!=client&&!(client==claudeState&&installingClaude);
            }
        }
        private void RequestConnection(CheckTarget target)
        {
            if(!CanRequestCheck(target))return;
            connectionQueue.Add(target);
            DrainConnectionQueue();
            if(connectionQueue.Contains(target))RenderUpdate();
        }
        private bool RemoveQueuedCheck(CheckTarget target)
        {
            if(!connectionQueue.Remove(target))return false;
            reconnectReadOnlyChecks.Remove(target);
            RenderUpdate();
            return true;
        }
        private void RenderQueueCancel(WorkspaceButton button,CheckTarget target)
        {
            bool queued=connectionQueue.Contains(target);
            if(queued)button.Enabled=true;
            bool desktopTarget=target==CheckTarget.CodexDesktop||target==CheckTarget.ClaudeDesktop;
            string caption=queued?"Cancel queued check":desktopTarget?"Stop Desktop monitoring":"Stop launcher CLI";
            string prior;
            if(!sourceText.TryGetValue(button,out prior)||prior!=caption)button.Text=caption;
            if(queued)button.AccessibleDescription=L(caption);
        }
        private readonly Action<bool> queuedCliOverride;
        private readonly Action queuedDesktopOverride;
        private Action<CheckTarget> queuedCheckFixture;
        private void DrainConnectionQueue()
        {
            if(closing||ConnectionWorkerBusy()||codexRefreshClock.ElapsedMilliseconds<queueNetworkSettleUntil||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
            while(connectionQueue.Count>0)
            {
                var target=connectionQueue[0];connectionQueue.RemoveAt(0);
                bool readOnlyReplay=reconnectReadOnlyChecks.Remove(target);
                if(!CanRequestCheck(target)){RenderUpdate();continue;}
                if(queuedCheckFixture!=null){queuedCheckFixture(target);RenderUpdate();return;}
                bool replayable=target==CheckTarget.CodexDesktop||target==CheckTarget.ClaudeDesktop||readOnlyReplay||
                    (target==CheckTarget.CodexCli?!autoRepair.Checked:!autoRepairClaude.Checked);
                switch(target)
                {
                    case CheckTarget.CodexDesktop:
                        if(queuedDesktopOverride!=null)queuedDesktopOverride();else CheckDesktop(readOnlyReplay);break;
                    case CheckTarget.ClaudeDesktop:CheckClaudeDesktopInventory(readOnlyReplay);break;
                    default:
                        if(queuedCliOverride!=null)queuedCliOverride(false);
                        else BeginScan(false,false,target==CheckTarget.CodexCli?codexState:claudeState,readOnlyReplay);
                        break;
                }
                explicitCheckTarget=replayable?(CheckTarget?)target:null;
                explicitCheckOperation=replayable?(target==CheckTarget.ClaudeDesktop?claudeDesktopInventoryOperation:active):null;
                return;
            }
        }
        private void SetConnectionButton(WorkspaceButton button,string tone,string caption,string client,CheckTarget target)
        {
            bool waiting=connectionQueue.Contains(target);
            SetStatusButton(button,waiting?"busy":tone,waiting?"Queued":caption,client);
            if(waiting)button.AccessibleDescription=L("Queued");
        }
        private void SetCheckStatus(ClientCheck owner,string value)
        {
            owner.Status=value;
            if(owner==CurrentCheck)status.Text=value;
        }
        // Keep enough non-secret context to repeat the same explicit Connect
        // request, but do not treat an initial transport failure as a receipt.
        private bool WatchInitialCliTransport(ClientCheck owner,RouteProfile route,string exe,string project,string path,
            bool authOk,long generation,CancellationToken token)
        {
            if(closing||token.IsCancellationRequested||route==null||!authOk||
                (owner==codexState&&!managedCliPreview)||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||
                !owner.Guard.TryRevoke(generation))return false;
            owner.Route=route;owner.Exe=exe;owner.Folder=project;owner.SearchPath=path;owner.Auth=true;
            owner.Doctor=false;owner.WebsiteWarning=false;
            if(owner==codexState)ScheduleCodexRecovery("Initial transport unavailable.");
            else ScheduleClaudeRecovery("Initial transport unavailable.");
            WriteActivity("Initial transport unavailable; same-route recovery scheduled. No client opened.");
            return true;
        }
        private async void BeginScan(bool offerMissingInstall=false,bool openAfterCheck=false,ClientCheck owner=null,bool readOnlyReplay=false)
        {
            if(owner==null)owner=CurrentCheck;
            if(active!=null||updating||launchPending||claudeDesktopInventoryOperation!=null||owner.DisconnectPending)return;
            if(!ValidRouteInput(mode.Text,proxy.Text)){RenderRouteInput();return;}
            if(owner==codexState)StopCodexRefresh();else StopClaudeRefresh();
            owner.Reset();runningCliCheck=owner;SetCheckStatus(owner,"Checking configured route...");Stage(0,"Connection not verified",owner);
            string selectedTool = owner==codexState ? "codex" : "claude";
            BeginActivity(selectedTool,true,"Starting a new readiness check.");
            if(selectedTool=="claude")WriteActivity("Using the official Claude account route. Inherited alternate API address and credentials are not passed to the client.");
            string selectedMode = mode.Text, manual = proxy.Text, project = folder.Text;
            bool allowRepair=!readOnlyReplay&&(selectedTool=="codex"?autoRepair.Checked:autoRepairClaude.Checked),repairAttempted=false,offerInstall=false,openReady=false;
            var own = new CancellationTokenSource();
            active = own; scan.Enabled = daily.Enabled = readinessButton.Enabled = false; cancel.Enabled = true; RenderUpdate();
            long generation = owner.Guard.Begin();
            Stage(1, "1 / 6   Locate installed tool",owner);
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
                    owner.RepairEligible=await Task.Run(delegate{return ReadRepairVersion(packagePath,selectedTool)!=null;},own.Token);
                    SetCheckStatus(owner,npmPackagePresent?"Official npm package found but CLI launcher missing or not discoverable. No network check was performed.":"Client installation not found; no network check was performed.");
                    Stage(0, "Client discovery failed",owner);
                    offerInstall=offerMissingInstall&&selectedTool=="claude"&&!owner.RepairEligible&&selectedMode=="System";
                    WriteActivity("["+selectedTool+"] "+(npmPackagePresent?"Possible incomplete npm installation. "+(allowRepair?"Recovery did not succeed.":"Enable repair consent in Settings and recheck."):"CLI not installed or not discovered in supported local locations. Use Clients > Official setup. No installation attempted."));
                    return;
                }
                WriteActivity("["+selectedTool+"] Installed CLI path selected (publisher not verified).");
                RouteProfile profile = await Task.Run(delegate { return RouteProfile.Select(selectedMode, manual, endpoints); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(readOnlyReplay&&!profile.CanResumeInterruptedCheck(selectedMode))
                {
                    SetCheckStatus(owner,RouteProfile.InterruptedRouteNeedsConfirmation);
                    Stage(0,"Connection not verified",owner);
                    WriteActivity("["+selectedTool+"] "+RouteProfile.InterruptedRouteNeedsConfirmation);return;
                }
                if(openBotManual.Checked&&profile.IsDirect)
                    WriteActivity("OpenBot-only proxy is not used by this CLI. Select a CLI route in Connection settings if needed.");
                Stage(2, "2 / 6   Verify client startup",owner);
                // Probe outside the project. Never send a model prompt or log raw client output.
                ProcessStartInfo psi = CliPathGuard.Create(exe, "--version", false, Environment.SystemDirectory,searchPath);
                profile.Apply(psi);if(selectedTool=="claude")ProviderDiagnostics.UseOfficialClaudeAccount(psi);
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
                        psi=CliPathGuard.Create(exe,"--version",false,Environment.SystemDirectory,searchPath);profile.Apply(psi);if(selectedTool=="claude")ProviderDiagnostics.UseOfficialClaudeAccount(psi);
                        version=await Task.Run(delegate{return DiagnosticRunner.Run(psi,10000,own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                    }
                }
                if(selectedTool=="claude"&&!version.TimedOut&&version.OutputComplete&&version.ExitCode!=0&&(version.Output??"").IndexOf("Missing optional dependency @anthropic-ai/claude-code-",StringComparison.Ordinal)>=0)
                {
                    string portable=await Task.Run(delegate{return CliPathGuard.ResolveClaudePortable(full,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(portable!=null&&!String.Equals(portable,exe,StringComparison.OrdinalIgnoreCase))
                    {
                        WriteActivity("[claude] Incomplete npm installation; checking existing WinGet Claude Code executable. No new installation or account change.");
                        ProcessStartInfo portableInfo=CliPathGuard.Create(portable,"--version",false,Environment.SystemDirectory,searchPath);
                        profile.Apply(portableInfo);ProviderDiagnostics.UseOfficialClaudeAccount(portableInfo);
                        ProbeResult portableVersion=await Task.Run(delegate{return DiagnosticRunner.Run(portableInfo,10000,own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        if(!portableVersion.TimedOut&&portableVersion.OutputComplete&&portableVersion.ExitCode==0)
                        {
                            exe=portable;version=portableVersion;
                            WriteActivity("[claude] Existing WinGet executable started successfully; continuing readiness checks.");
                        }
                        else WriteActivity("[claude] WinGet executable startup not verified; original installation error retained.");
                    }
                }
                if(version.TimedOut||version.ExitCode!=0||!version.OutputComplete)
                {
                    string detail=version.TimedOut?"CLI version check timed out.":!version.OutputComplete?"CLI version output incomplete.":"CLI version check failed; exit code "+version.ExitCode+".";
                    if(version.OutputComplete&&((selectedTool=="codex"&&MissingCodexDependency(version))||(selectedTool=="claude"&&(version.Output??"").IndexOf("Missing optional dependency @anthropic-ai/claude-code-",StringComparison.Ordinal)>=0)))
                    {
                        string prefix=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm");
                        string packagePath=Path.Combine(prefix,"node_modules",OfficialNpmPackage(selectedTool).Replace('/','\\'),"package.json");
                        owner.RepairEligible=String.Equals(exe,Path.Combine(prefix,selectedTool+".cmd"),StringComparison.OrdinalIgnoreCase)&&await Task.Run(delegate{return ReadRepairVersion(packagePath,selectedTool)!=null;},own.Token);
                        detail="Official npm installation incomplete: platform dependency missing. Review repair consent or official setup.";
                    }
                    throw new InvalidOperationException(detail);
                }
                WriteActivity("["+selectedTool+"] CLI version command completed.");
                // Installation and local authentication are separate evidence from network reachability.
                WriteActivity("["+selectedTool+"] Local executable startup verified; no model request sent.");
                Stage(3, "3 / 6   Check local authentication",owner);
                string authCommand = selectedTool == "codex" ? "login status" : "auth status";
                ProcessStartInfo authInfo = CliPathGuard.Create(exe, authCommand, false, Environment.SystemDirectory,searchPath);
                profile.Apply(authInfo);if(selectedTool=="claude")ProviderDiagnostics.UseOfficialClaudeAccount(authInfo);
                ProbeResult auth = await Task.Run(delegate { return DiagnosticRunner.Run(authInfo, 15000, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                bool authOk = !auth.TimedOut && auth.OutputComplete && auth.ExitCode == 0;
                if(selectedTool=="claude")
                {
                    ClaudeAuthState state=ProviderDiagnostics.ClaudeAuth(auth,true);
                    authOk=state==ClaudeAuthState.Configured;
                    WriteActivity(authOk ? "Claude reports local authentication configured; subscription, access eligibility and model readiness are not verified." :
                        state==ClaudeAuthState.SignedOut ? "Claude reports not signed in; consult the official login instructions if eligible." :
                        "Claude authentication status unavailable or unrecognized; no automatic launch.");
                }
                else WriteActivity(authOk ? "Official CLI reports local authentication configured." : "Local authentication not confirmed; consult official support if needed.");
                if(selectedTool=="claude"&&!authOk)
                {
                    SetCheckStatus(owner,"Local sign-in not confirmed");
                    Stage(0,"Sign-in unconfirmed",owner);
                    WriteActivity("Official Claude sign-in is not confirmed; no endpoint probe or model request was sent by this check. Open remains disabled. If eligible, sign in using the official Claude CLI (claude auth login), then recheck. Account plan has not been verified.");
                    return;
                }
                Stage(4, "4 / 6   Check selected network route",owner);
                WriteActivity(profile.Description + " | Windows curl | TLS verification enabled");
                bool localReady = await Task.Run(delegate { return profile.CheckLocalListener(1500, own.Token); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!localReady)
                {
                    if(WatchInitialCliTransport(owner,profile,exe,full,searchPath,authOk,generation,own.Token))return;
                    throw new InvalidOperationException("The selected local HTTP proxy is not accepting TCP connections. Start the configured proxy or review its port. No fallback route attempted.");
                }
                bool websiteWarning=false,claudeApiReachable=false;
                foreach (Uri endpoint in endpoints)
                {
                    HttpsProbe result = await Task.Run(delegate { return profile.Probe(endpoint, own.Token); }, own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    WriteActivity("["+selectedTool+"] "+endpoint.Host + ": " + result.Detail+"; origin status="+result.Status+"; proxy CONNECT="+result.ConnectStatus);
                    if(selectedTool=="claude"&&endpoint.Host=="api.anthropic.com"&&result.Reachable)claudeApiReachable=true;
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
                        if(selectedTool=="claude"&&claudeApiReachable&&IsAdvisoryClaudeWebsiteFailure(claudeApiReachable,endpoint,result))
                        {
                            websiteWarning=true;
                            WriteActivity("[claude] claude.ai returned origin HTTP 403 after api.anthropic.com returned an HTTP response. CLI launch withheld; account and model access remain unverified.");
                            continue;
                        }
                        if(result.MayObserveSameRoute&&WatchInitialCliTransport(owner,profile,exe,full,searchPath,authOk,generation,own.Token))return;
                        SetCheckStatus(owner,result.ExitCode==28?"Network request timed out. Review diagnostic details.":endpoint.Host + ": " + result.Detail);
                        Stage(0, "Endpoint check stopped",owner);
                        WriteActivity("No alternate route or automatic retry will be attempted. Consult the provider's official support and access policies if access was denied.");
                        return;
                    }
                }
                Stage(5, "5 / 6   Provider diagnostics and route recheck",owner);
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
                    if(!doctorOk)
                    {
                        string evidence=ProviderDiagnostics.CodexFailureEvidence(doctor);
                        WriteActivity("[codex] "+evidence);
                        // Only retry a diagnosed transient failure, never an access denial,
                        // authentication failure or unknown report, and never switch routes.
                        if(ProviderDiagnostics.CodexSameRouteRetryEligible(doctor))
                        {
                            WriteActivity("[codex] Temporary transport failure; one bounded retry on the unchanged route.");
                            await Task.Delay(1500,own.Token);
                            RouteProfile retryRoute=await Task.Run(delegate{return RouteProfile.Select(selectedMode,manual,endpoints);},own.Token);
                            own.Token.ThrowIfCancellationRequested();
                            if(!profile.SameRoute(retryRoute))throw new InvalidOperationException("Configured route changed. Verify again.");
                            ProcessStartInfo retryInfo=CliPathGuard.Create(exe,"doctor --network-only --json",false,Environment.SystemDirectory,searchPath);
                            profile.Apply(retryInfo);
                            doctor=await Task.Run(delegate{return DiagnosticRunner.Run(retryInfo,65000,own.Token);},own.Token);
                            own.Token.ThrowIfCancellationRequested();
                            WriteActivity("[codex] Doctor recheck: "+ProviderDiagnostics.CodexJsonSummary(doctor,out doctorOk));
                            if(!doctorOk)WriteActivity("[codex] "+ProviderDiagnostics.CodexFailureEvidence(doctor));
                        }
                        if(!doctorOk)WriteActivity("[codex] Readiness unconfirmed. Review official network diagnostics; no account or route change attempted.");
                    }
                    if(!doctorOk&&ProviderDiagnostics.CodexMayArmInitialRecovery(doctor,websiteWarning)&&
                        WatchInitialCliTransport(owner,profile,exe,full,searchPath,authOk,generation,own.Token))return;
                }
                if(selectedTool=="codex"&&websiteWarning&&(!authOk||!doctorOk))
                {
                    SetCheckStatus(owner,"Public website check failed; official Codex readiness not confirmed.");
                    Stage(0,"Endpoint check stopped",owner);
                    WriteActivity("Launch withheld. Review the official diagnostics; no alternate route.");return;
                }
                own.Token.ThrowIfCancellationRequested();
                RouteProfile current = await Task.Run(delegate { return RouteProfile.Select(selectedMode, manual, endpoints); }, own.Token);
                own.Token.ThrowIfCancellationRequested();
                if (!profile.SameRoute(current)) throw new InvalidOperationException("Configured route changed during diagnostics. Recheck before launch.");
                if (!owner.Guard.TryComplete(generation)) throw new OperationCanceledException();
                owner.Route = profile; owner.SearchPath=searchPath;owner.Exe = exe; owner.Folder = full; owner.Auth = authOk; owner.Doctor = doctorOk;owner.WebsiteWarning=websiteWarning;
                if(selectedTool=="codex"&&authOk&&doctorOk&&!websiteWarning)ScheduleCodexRefresh();
                if(selectedTool=="claude"&&authOk&&!websiteWarning)ScheduleClaudeRefresh();
                launch.Enabled = false; // RenderUpdate enables Open only when its checks pass.
                if(CurrentCheck==owner)routeSummary.Text=selectedMode+" route • Checks completed";
                RefreshClients();
                desktop.Enabled=DesktopCanOpen();
                string statusPrefix=selectedTool=="codex"&&websiteWarning?"Public website transport check incomplete; official Codex diagnostics passed on the selected route. ":selectedTool=="codex"&&doctorOk?"Codex network checks passed. ":"HTTPS reachable; tool network readiness not fully verified. ";
                SetCheckStatus(owner,selectedTool=="claude"&&websiteWarning?ClaudeCliAccessWarning:statusPrefix+(authOk?"Local auth configured. ":"Auth not confirmed. ")+"No model request was sent.");
                Stage(6, "6 / 6   Checks finished - review status",owner);
                WriteActivity(selectedTool=="codex"&&authOk&&doctorOk&&!websiteWarning?"Network and local-auth diagnostics are rechecked while the launcher is open; this does not verify a live model session. No raw authentication output was logged.":"Connection check expires in 120 seconds. No raw authentication output was logged.");
                openReady=openAfterCheck&&(selectedTool!="claude"||!websiteWarning)&&DailyLaunchPolicy.CanLaunchAfterCheck(selectedTool,owner.Guard.IsFresh(),authOk,doctorOk);
                WriteActivity("["+selectedTool+"] "+(openReady?"Explicit Open request: checks completed; preparing official client.":selectedTool=="claude"&&(!authOk||websiteWarning)?"Readiness check finished. Open is disabled until authentication and network checks pass; no client started.":"Readiness check finished. Explicit Open action required; no client started."));
            }
            catch (OperationCanceledException) { if (!closing) { SetCheckStatus(owner,"Check cancelled or invalidated. Verify again."); Stage(0, "Cancelled",owner); } }
            catch (Exception ex) { if (!closing) { string detail=ex is InvalidOperationException || ex is ArgumentException ? ex.Message : "Diagnostic error: " + ex.GetType().Name; SetCheckStatus(owner,detail); Stage(0, "Check failed",owner); WriteActivity("["+selectedTool+"] "+detail); } }
            finally
            {
                EndActivity(owner.Stage=="Cancelled"?"Cancelled":owner.Status);
                active = null; runningCliCheck=null; own.Dispose();
                if (!closing) { scan.Enabled = daily.Enabled = readinessButton.Enabled = true; cancel.Enabled = false; RenderUpdate();
                    if(offerInstall&&!offlineMode&&tool.SelectedIndex==1&&mode.Text=="System"&&owner.Stage=="Client discovery failed"){ShowPage("Connection");InstallMissingClaude();}
                }
            }
            if(openReady&&!closing&&!offlineMode&&active==null&&owner.Guard.IsFresh()&&tool.SelectedIndex==(selectedTool=="codex"?0:1))Launch();
        }
        internal static string SelfTestTrace;
        private static void TraceTest(string stage)
        {
            if(SelfTestTrace!=null)File.AppendAllText(SelfTestTrace,stage+Environment.NewLine);
        }
        internal static bool OfflineSmokeTest()
        {
            TraceTest("Provider card symmetric layout");
            foreach(float scale in new[]{1f,1.25f,1.5f,2f})
            foreach(int width in new[]{180,320,420})
            {
                Size size=new Size((int)(width*scale),(int)(112*scale));
                Rectangle[] ltr=WorkspaceButton.ClientLayout(size,scale,(int)(24*scale),(int)(18*scale),false);
                Rectangle[] rtl=WorkspaceButton.ClientLayout(size,scale,(int)(24*scale),(int)(18*scale),true);
                for(int i=0;i<3;i++)
                {
                    if(ltr[i]!=rtl[i]||Math.Abs(ltr[i].Left+ltr[i].Right-size.Width)>1||ltr[i].Top<0||ltr[i].Bottom>size.Height)return false;
                    if(i>0&&ltr[i-1].Bottom>ltr[i].Top)return false;
                }
                if(Math.Abs(ltr[0].Top+ltr[2].Bottom-size.Height)>1||ltr[3].Left+rtl[3].Right!=size.Width||ltr[3].IntersectsWith(ltr[0])||rtl[3].IntersectsWith(rtl[0]))return false;
            }
            TraceTest("Rendered provider glyph centering");
            foreach(int width in new[]{180,181,320,321})
            foreach(bool dark in new[]{true,false})
            foreach(string mark in new[]{"Clients","Claude"})
            using(var card=new WorkspaceButton{Width=width,Height=112,Text="Example",Provider="Example",Glyph=mark,Dark=dark,Font=new Font("Segoe UI Semibold",13F),BackColor=dark?Color.FromArgb(38,40,44):Color.FromArgb(234,230,222)})
            using(var bitmap=new Bitmap(width,112))
            {
                card.DrawToBitmap(bitmap,new Rectangle(0,0,width,112));
                int left=width,right=-1,top=112,bottom=-1;
                // Inspect actual colored glyph pixels, excluding marker and title.
                for(int y=3;y<54;y++)for(int x=width/2-24;x<=width/2+24;x++)
                {
                    Color p=bitmap.GetPixel(x,y);
                    bool colored=mark=="Claude"?p.R-p.B>30&&p.R-p.G>12:p.G-p.R>25&&p.B-p.R>25;
                    if(colored){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
                }
                if(!SystemInformation.HighContrast&&(right-left<10||bottom-top<8||Math.Abs(left+right-(width-1))>2))return false;
            }
            TraceTest("Rounded workspace surfaces: actual rendering in both palettes");
            foreach(bool dark in new[]{true,false})
            using(var bitmap=new Bitmap(200,84))
            using(var graphics=Graphics.FromImage(bitmap))
            {
                Color canvas=dark?Color.FromArgb(25,27,30):WorkspaceLight.Canvas,face=dark?Color.FromArgb(38,40,44):WorkspaceLight.Card;
                WorkspaceSurface.Paint(graphics,new Rectangle(0,0,200,84),canvas,face,WorkspaceLight.Border,16);
                if(bitmap.GetPixel(0,0).ToArgb()!=canvas.ToArgb()||bitmap.GetPixel(199,83).ToArgb()!=canvas.ToArgb()||
                    bitmap.GetPixel(100,42).ToArgb()!=face.ToArgb()||bitmap.GetPixel(100,0).ToArgb()==canvas.ToArgb())return false;
            }
            TraceTest("Vector mark rendering");
            foreach(int size in new[]{16,34,48,68,128})
            using(var bitmap=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using(var graphics=Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);WorkspaceBrand.DrawMark(graphics,new Rectangle(0,0,size,size));
                // Owner-approved arrow: red top, orange left, yellow bottom,
                // green right, on a frameless matte blue-charcoal rounded tile.
                int red=0,orange=0,yellow=0,green=0;
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    Color pixel=bitmap.GetPixel(x,y);
                    if(pixel.A<(size==16?96:160))continue;
                    if(y<size/3&&pixel.R>200&&pixel.G<115&&pixel.B<110)red++;
                    if(x<size/3&&pixel.R>200&&pixel.G>=115&&pixel.G<185&&pixel.B<100)orange++;
                    // At 16px GDI+ blends the 1.5px yellow stroke with the
                    // opaque dark tile. Check its hue and contrast rather than
                    // requiring an unblended full-intensity yellow pixel.
                    if(y>size*2/3&&(size==16?pixel.R>130&&pixel.G>110&&pixel.G*100>=pixel.R*72&&pixel.B<100:pixel.R>200&&pixel.G>=185&&pixel.B<120))yellow++;
                    if(x>size*2/3&&pixel.R<110&&pixel.G>155&&pixel.B<160)green++;
                }
                int center=(size-1)/2;
                // At 16px the rounded edge can partially cover a corner pixel.
                int cornerLimit=size==16?64:0;
                bool clear=bitmap.GetPixel(0,0).A<=cornerLimit&&bitmap.GetPixel(size-1,0).A<=cornerLimit&&bitmap.GetPixel(0,size-1).A<=cornerLimit&&bitmap.GetPixel(size-1,size-1).A<=cornerLimit;
                int tile=Color.FromArgb(32,38,46).ToArgb();
                bool slate=bitmap.GetPixel(center,center).ToArgb()==tile&&bitmap.GetPixel(center,Math.Max(1,size/16)).ToArgb()==tile;
                Color edge=bitmap.GetPixel(center,0);
                bool frameless=size<128||(edge.A>=160&&edge.R==32&&edge.G==38&&edge.B==46);
                TraceTest("Frameless blue-charcoal mark "+size+"px: clear corners="+clear+"; tile="+slate+"; no frame="+frameless+"; red="+red+"; orange="+orange+"; yellow="+yellow+"; green="+green);
                if(!clear||!slate||!frameless||red<1||orange<1||yellow<1||green<1)return false;
            }
            TraceTest("Policy fixtures");
            string fixture=Path.Combine(Path.GetTempPath(),"vaumis-install-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(fixture);
            try
            {
                string fake=Path.Combine(fixture,"winget.exe");File.WriteAllText(fake,"fixture");
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=true,ExitCode=unchecked((int)0x8A150002u)}).Contains("APPINSTALLER_CLI_ERROR_INVALID_CL_ARGUMENTS"))return false;
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=true,ExitCode=unchecked((int)0x8A150005u)}).Contains("cancellation"))return false;
                if(SafeWinGetVersion(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput="v1.11.350"})!="1.11.350")return false;
                if(SafeWinGetVersion(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput="user=secret"})!="unrecognized")return false;
                if(SafeWinGetVersion(new ProbeResult{ExitCode=1,OutputComplete=true,StandardOutput="v1.11.350"})!="unverified")return false;
                const string policyFixture="Admin Setting                     State\r\nProxyCommandLineOptions           Disabled\r\nDefaultProxy                      https://example.invalid/private?token=secret\r\n";
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput=policyFixture})!=false)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput=policyFixture.Replace("\r\n","\n")})!=false)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput=policyFixture.Replace("Disabled","Enabled")})!=true)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput=policyFixture.Replace("Disabled","Désactivé")})!=null)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput=policyFixture.Replace("ProxyCommandLineOptions","WrongProxyCommandLineOptions")})!=null)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,StandardOutput=policyFixture+policyFixture})!=null)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=false,StandardOutput=policyFixture})!=null)return false;
                if(WinGetProxyOptionState(new ProbeResult{ExitCode=0,OutputComplete=true,TimedOut=true,StandardOutput=policyFixture})!=null)return false;
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=true,ExitCode=unchecked((int)0x8A150008u)}).Contains("download failed"))return false;
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=true,ExitCode=unchecked((int)0x8A150011u)}).Contains("Do not bypass"))return false;
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=true,ExitCode=unchecked((int)0x8A150014u)}).Contains("not found"))return false;
                if(ClaudeInstallerStage("Downloading https://example.invalid/private?token=secret")!="Downloading official Claude Code package.")return false;
                if(ClaudeInstallerStage("Downloading test\nSuccessfully verified installer hash\nStarting package install")!="Installing verified Claude Code package.")return false;
                if(ClaudeInstallerStage("token=secret")!=null)return false;
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=true,ExitCode=unchecked((int)0x80190193u)}).Contains("403"))return false;
                if(!ClaudeInstallNeedsVerification(new ProbeResult{ExitCode=0,OutputComplete=false}))return false;
                if(!ClaudeInstallNeedsVerification(new ProbeResult{ExitCode=unchecked((int)0x8A150061u)}))return false;
                if(ClaudeInstallNeedsVerification(new ProbeResult{ExitCode=0,TimedOut=true})||ClaudeInstallNeedsVerification(new ProbeResult{ExitCode=unchecked((int)0x80190193u)}))return false;
                if(!ClaudeInstallFailure(new ProbeResult{ExitCode=unchecked((int)0x8A150105u)}).Contains("disk space"))return false;
                if(!ClaudeInstallFailure(new ProbeResult{TimedOut=true}).Contains("timed out"))return false;
                if(!ClaudeInstallFailure(new ProbeResult{OutputComplete=false}).Contains("incomplete"))return false;
                string installOptions="Windows Package Manager\r\nusage: winget install [<options>]\r\n"+
                    "  --id  Package identifier\r\n  -e,--exact  Exact match\r\n  -s,--source  Source\r\n"+
                    "  --scope  Scope\r\n  -h,--silent  Silent install\r\n  --accept-package-agreements  Package agreement\r\n"+
                    "  --accept-source-agreements  Source agreement\r\n  --verbose,--verbose-logs  Log output\r\n"+
                    "  --disable-interactivity  Disable interactive prompts\r\n  --proxy  Use proxy\r\n  --no-proxy  Direct route";
                bool disableInteractivity;
                var directRoute=new RouteProfile(null);
                var proxyRoute=new RouteProfile(RouteProfile.ParseProxy("http://127.0.0.1:8080"));
                if(ClaudeInstallCompatibility(installOptions,directRoute,out disableInteractivity)!=null||!disableInteractivity)return false;
                if(ClaudeInstallCompatibility(installOptions.Replace("--no-proxy","--no-proxy-extra"),directRoute,out disableInteractivity)==null)return false;
                if(ClaudeInstallCompatibility(installOptions.Replace("--id  Package identifier","--id-extra  See --id"),directRoute,out disableInteractivity)==null)return false;
                if(ClaudeInstallCompatibility(installOptions.Replace("--source  Source","--source-extra  Source"),directRoute,out disableInteractivity)==null)return false;
                if(ClaudeInstallCompatibility(installOptions,proxyRoute,out disableInteractivity)!=null)return false;
                if(ClaudeInstallCompatibility(installOptions.Replace("--proxy  Use proxy","--proxy-extra  Use --proxy"),proxyRoute,out disableInteractivity)==null)return false;
                if(ClaudeInstallCompatibility(installOptions.Replace("--disable-interactivity  Disable interactive prompts","--example  Try --disable-interactivity"),directRoute,out disableInteractivity)!=null||disableInteractivity)return false;
                var install=ClaudeInstallCommand(fake,new RouteProfile(null),disableInteractivity);
                if(install.FileName!=fake||install.UseShellExecute||!install.Arguments.Contains("--id Anthropic.ClaudeCode --exact --source winget --scope user")||!install.Arguments.Contains("--verbose-logs")||!install.Arguments.Contains("--no-proxy")||install.Arguments.Contains("--disable-interactivity")||install.Arguments.Contains("--force")||install.Arguments.Contains("--ignore-security-hash"))return false;
                var modernInstall=ClaudeInstallCommand(fake,new RouteProfile(null),true);
                if(!modernInstall.Arguments.Contains("--disable-interactivity"))return false;
                var proxyInstall=ClaudeInstallCommand(fake,new RouteProfile(RouteProfile.ParseProxy("http://127.0.0.1:8080")),true);
                if(!proxyInstall.Arguments.Contains("--proxy \"http://127.0.0.1:8080/\""))return false;
                bool rejected=false;try{ClaudeInstallCommand(Path.Combine(fixture,"other.exe"),new RouteProfile(null));}catch(InvalidOperationException){rejected=true;}if(!rejected)return false;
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
            var claudeSite=new Uri("https://claude.ai/");
            var anthropicApi=new Uri("https://api.anthropic.com/");
            if(!IsAdvisoryClaudeWebsiteFailure(true,claudeSite,new HttpsProbe(403,0,0,"fixture"))||
               !IsAdvisoryClaudeWebsiteFailure(true,claudeSite,new HttpsProbe(403,200,0,"fixture"))||
               IsAdvisoryClaudeWebsiteFailure(false,claudeSite,new HttpsProbe(403,200,0,"fixture"))||
               IsAdvisoryClaudeWebsiteFailure(true,anthropicApi,new HttpsProbe(403,200,0,"fixture"))||
               IsAdvisoryClaudeWebsiteFailure(true,claudeSite,new HttpsProbe(403,407,0,"fixture"))||
               IsAdvisoryClaudeWebsiteFailure(true,claudeSite,new HttpsProbe(451,200,0,"fixture"))||
               IsAdvisoryClaudeWebsiteFailure(true,claudeSite,new HttpsProbe(403,200,35,"fixture")))return false;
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
                    page.SetOffset(0);
                }
                var longRow=new Label{AutoSize=false,Height=900,Dock=DockStyle.Fill,Text="Scrollable fixture"};
                layout.RowCount=2;layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(longRow,0,1);page.PerformLayout();
                if(page.AutoScroll||page.ScrollRange<=0)return false;
                page.SetOffset(Int32.MaxValue);if(page.ScrollOffset!=page.ScrollRange)return false;
                page.SetOffset(-1);if(page.ScrollOffset!=0)return false;
            }
            TraceTest("Selected language survives a fresh dashboard");
            string savedLanguage=Path.Combine(Path.GetTempPath(),"vaumis-language-ui-"+Guid.NewGuid().ToString("N")+".v1");
            try
            {
                new AppearancePreferences("Dark","fa",false).Save(savedLanguage);
                using(var first=new Dashboard(true,testAppearancePath:savedLanguage))
                {
                    if(first.uiLanguage!="fa")return false;
                    first.language.SelectedIndex=UiLanguage.Index("en");
                    if(first.uiLanguage!="en"||AppearancePreferences.Load(savedLanguage).Language!="en")return false;
                }
                using(var restarted=new Dashboard(true,testAppearancePath:savedLanguage))
                {
                    if(restarted.uiLanguage!="en"||restarted.language.SelectedIndex!=UiLanguage.Index("en")||restarted.autoUpdates.Checked)return false;
                }
            }
            finally{if(File.Exists(savedLanguage))File.Delete(savedLanguage);}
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
                if(d.settingsSection!="Software updates"||d.settingsSections.Count!=5||d.settingsTabs.Count!=5)return false;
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
                    if(!d.daily.Enabled||!d.scan.Enabled||d.desktop.Enabled||d.checkUpdate.Enabled)return false;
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
                if (d.launch.Enabled || d.desktop.Enabled || d.cancel.Enabled || d.proxy.Enabled) return false;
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
                if(d.launch.Enabled||d.desktop.Enabled||d.cancel.Enabled)return false;
                TraceTest("Slim rounded progress, RTL and LTR");
                if(!SystemInformation.HighContrast)
                using(var host=new Panel{BackColor=Color.FromArgb(25,27,30)})
                using(var bar=new WorkspaceProgress{Size=new Size(120,12),BackColor=Color.FromArgb(62,67,74),ForeColor=Color.FromArgb(44,151,157),Maximum=6,Value=3})
                using(var sample=new Bitmap(120,12))
                {
                    host.Controls.Add(bar);
                    foreach(var direction in new[]{RightToLeft.No,RightToLeft.Yes})
                    {
                        bar.RightToLeft=direction;bar.DrawToBitmap(sample,new Rectangle(0,0,120,12));
                        if(sample.GetPixel(20,0).ToArgb()!=host.BackColor.ToArgb())return false;
                        if(sample.GetPixel(direction==RightToLeft.No?20:100,6).ToArgb()!=bar.ForeColor.ToArgb())return false;
                        if(sample.GetPixel(direction==RightToLeft.No?100:20,6).ToArgb()!=bar.BackColor.ToArgb())return false;
                    }
                }
                TraceTest("Four-target FIFO connection queue and single progress");
                using(var pending=new CancellationTokenSource())
                {
                    var q=d; // Reuse the hidden dashboard; the following test exercises the real buttons.
                    var starts=new List<CheckTarget>();
                    q.queuedCheckFixture=starts.Add;
                    q.mode.SelectedIndex=q.mode.Items.IndexOf("System");
                    q.active=pending;q.runningCliCheck=q.codexState;
                    q.BeginActivity("codex",true,"Synthetic Codex check");
                    q.RenderUpdate();
                    if(q.daily.Enabled||!q.desktopCheck.Enabled||!q.chooseClaude.Enabled)return false;
                    q.RequestConnection(CheckTarget.CodexDesktop);
                    q.tool.SelectedIndex=1;
                    if(q.CurrentCheck!=q.claudeState||!q.activityRunning||q.homeActivityOwner.Text!="Codex CLI"||!q.claudeDesktopInventoryButton.Enabled||!q.claudeCheck.Enabled)return false;
                    q.RequestConnection(CheckTarget.ClaudeDesktop);q.RequestConnection(CheckTarget.ClaudeCli);
                    q.RequestConnection(CheckTarget.ClaudeCli);
                    if(starts.Count!=0||q.connectionQueue.Count!=3||q.claudeCheck.Enabled||!q.claudeDisconnect.Enabled)return false;
                    if(!q.RemoveQueuedCheck(CheckTarget.ClaudeCli))return false;
                    if(pending.IsCancellationRequested||q.connectionQueue.Count!=2||!q.claudeCheck.Enabled)return false;
                    q.RequestConnection(CheckTarget.ClaudeCli);
                    q.SetCheckStatus(q.codexState,"Synthetic Codex result");
                    q.Stage(3,"Synthetic Codex step",q.codexState);
                    if(q.claudeState.Status=="Synthetic Codex result"||q.claudeState.Stage=="Synthetic Codex step")return false;
                    q.EndActivity("Synthetic done");q.active=null;q.runningCliCheck=null;
                    q.DrainConnectionQueue();q.DrainConnectionQueue();q.DrainConnectionQueue();
                    if(!starts.SequenceEqual(new[]{CheckTarget.CodexDesktop,CheckTarget.ClaudeDesktop,CheckTarget.ClaudeCli}))return false;
                    q.active=pending;q.runningCliCheck=q.claudeState;q.RequestConnection(CheckTarget.CodexCli);
                    if(q.connectionQueue.Count!=1)return false;
                    q.CancelCurrentCheck();
                    if(!pending.IsCancellationRequested||q.claudeState.Stage!="Cancelled"||q.codexState.Status!="Synthetic Codex result"||q.connectionQueue.Count!=1)return false;
                    q.Invalidate("Route changed.");
                    if(q.connectionQueue.Count!=0)return false;
                    q.active=null;q.runningCliCheck=null;
                }
                TraceTest("Shown-window action test");
                return UserActionSmokeTest()&&InitialTransportWatchFixture()&&ManagedNetworkRecoveryFixture()&&ManagedPreviewSmokeTest();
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
            RenderWorkspacePreviewMode(output,false);
            RenderWorkspacePreviewMode(Path.Combine(output,"managed-preview"),true);
        }
        private static void RenderWorkspacePreviewMode(string output,bool managedPreview)
        {
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"render-dimensions.csv"),"language,theme,page,requested_width,requested_height,actual_width,actual_height"+Environment.NewLine);
            using(var d=new Dashboard(true,null,null,null,null,managedPreview))
            {
                d.folder.Text=Environment.SystemDirectory;
                d.selectedClient.Text="Installation not checked.";
                d.status.Text="Check the selected environment to begin.";
                d.StartPosition=FormStartPosition.Manual;
                d.Location=new Point(10,10);
                d.Show();
                if(d.anthropicActions.RowCount!=4||d.anthropicActions.GetRow(d.claudeDesktopInventoryButton)!=0||d.anthropicActions.GetRow(d.claudeCheck)!=2)throw new InvalidOperationException("Claude Desktop/CLI home rows are inconsistent.");
                if(d.claudeDesktopClientsCheck.Parent==null||d.claudeDesktopClientsOpen.Parent==null||d.claudeDesktopClientsCheck.Enabled||d.claudeDesktopClientsOpen.Enabled)throw new InvalidOperationException("Offline preview unexpectedly enabled live Claude Desktop actions.");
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
                                if(managedPreview&&(!d.ToolActionsMatchTheirClientRows()||d.claudeDesktopOpen.Parent!=d.anthropicActions||d.claudeDisconnect.Parent!=d.anthropicActions))
                                    throw new InvalidOperationException("Managed Codex/Claude workspace parity failed.");
                            }
                            var actual=(WorkspacePage)d.pages[actualPage];
                            if(actual.ScrollRailVisible!=(actual.ScrollRange>0||actual.PersistentRail))throw new InvalidOperationException("Scrollbar does not match viewport overflow.");
                            if(actualPage=="Home"&&actual.ScrollRange>0)
                            {
                                actual.SetOffset(Int32.MaxValue);
                                if(actual.ScrollOffset!=actual.ScrollRange)throw new InvalidOperationException("Cannot reach the end of the provider workspace.");
                                actual.SetOffset(0);
                            }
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
        private bool ToolActionsMatchTheirClientRows()
        {
            return openAiActions.RowCount==4&&anthropicActions.RowCount==4&&
                SameToolActionRow(openAiActions,desktopCheck,desktopHome,desktopStopMonitoring,desktopStateText)&&
                SameToolActionRow(openAiActions,daily,codexOpen,codexDisconnect,codexStateText)&&
                SameToolActionRow(anthropicActions,claudeDesktopInventoryButton,claudeDesktopOpen,claudeDesktopStopMonitoring,claudeDesktopInventoryLabel)&&
                SameToolActionRow(anthropicActions,claudeCheck,claudeOpen,claudeDisconnect,claudeStateText);
        }
        private static bool SameToolActionRow(TableLayoutPanel grid,Button check,Button open,Button stop,Label evidence)
        {
            int row=grid.GetRow(check);
            return grid.ColumnCount==4&&row>=0&&grid.GetRow(open)==row&&grid.GetRow(stop)==row&&grid.GetRow(evidence)==row+1&&
                grid.GetColumn(check)==1&&grid.GetColumn(open)==2&&grid.GetColumn(stop)==3&&grid.GetColumnSpan(evidence)==4&&
                (!grid.Visible||check.Top==open.Top&&open.Top==stop.Top&&check.Height==open.Height&&open.Height==stop.Height);
        }
        private static bool InitialTransportWatchFixture()
        {
            TraceTest("Initial TCP outage scopes recovery without granting launch");
            using(var d=new Dashboard(true,null,null,null,null,true))
            {
                RouteProfile route=new RouteProfile(null);
                string project=Path.GetTempPath();
                long initial=d.codexState.Guard.Begin();
                if(d.WatchInitialCliTransport(d.codexState,route,"synthetic.exe",project,null,false,initial,CancellationToken.None)||
                    d.codexRecoveryPending||d.codexState.Guard.IsFresh())return false;
                if(!d.WatchInitialCliTransport(d.codexState,route,"synthetic.exe",project,null,true,initial,CancellationToken.None)||
                    !d.codexRecoveryPending||d.codexState.Doctor||d.codexState.Guard.IsFresh()||d.CanOpenCli(d.codexState))return false;
                d.desktopRegistration="OpenAI.Codex_2p2nqsd0c76g0!App";
                long desktop=d.desktopGuard.Begin();
                if(d.WatchInitialCodexDesktopTransport(route,"unknown",desktop,CancellationToken.None)||d.desktopRecoveryPending)return false;
                if(!d.WatchInitialCodexDesktopTransport(route,"ok",desktop,CancellationToken.None)||
                    !d.desktopRecoveryPending||d.desktopGuard.IsFresh()||d.DesktopCanOpen())return false;
                d.RecheckAfterNetworkChange();
                if(!d.codexRecoveryPending||d.codexState.Doctor||!d.desktopRecoveryPending||
                    d.codexState.Guard.IsFresh()||d.desktopGuard.IsFresh())return false;
                d.Invalidate("Route changed.");
                return !d.codexRecoveryPending&&!d.desktopRecoveryPending;
            }
        }
        private static bool ManagedNetworkRecoveryFixture()
        {
            TraceTest("Network notification and explicit invalidation in managed and legacy modes");
            foreach(bool managed in new[]{true,false})
            using(var d=new Dashboard(true,null,null,null,null,managed))
            {
                RouteProfile route=new RouteProfile(null);
                foreach(ClientCheck state in new[]{d.codexState,d.claudeState})
                {
                    state.Route=route;state.Exe="synthetic.exe";state.Folder=Path.GetTempPath();
                    state.Auth=true;state.Doctor=state==d.codexState;
                    if(!state.Guard.TryComplete(state.Guard.Begin()))return false;
                }
                d.ScheduleCodexRefresh();d.ScheduleClaudeRefresh();
                d.desktopRegistration="OpenAI.Codex_2p2nqsd0c76g0!App";
                d.RecordDesktopNetworkSuccess(route);
                if(!d.desktopGuard.TryComplete(d.desktopGuard.Begin()))return false;
                const string claudeId="Claude_pzs8sxrjxfjjc!Claude";
                d.claudeDesktopVerifiedId=claudeId;d.claudeDesktopTone="success";
                d.WatchClaudeDesktopRoute(claudeId,route);
                if(!d.claudeDesktopGuard.TryComplete(d.claudeDesktopGuard.Begin()))return false;
                d.openBotWatchedRoute=route;d.openBotRoute=route;
                d.openBotNetworkVerifiedAt=d.openBotPresenceClock.ElapsedMilliseconds;
                if(!d.openBotGuard.TryComplete(d.openBotGuard.Begin()))return false;
                d.claudeRecoveryPending=true;d.claudeRefreshDue=d.claudeRefreshClock.ElapsedMilliseconds+120000;
                d.codexRecoveryPending=true;d.codexRefreshDue=d.codexRefreshClock.ElapsedMilliseconds+120000;
                d.desktopRecoveryPending=true;d.desktopRefreshDue=d.desktopRefreshClock.ElapsedMilliseconds+120000;
                d.claudeDesktopRecoveryAttempts=5;
                d.claudeDesktopRefreshDue=d.claudeDesktopRefreshClock.ElapsedMilliseconds+120000;
                d.openBotHeartbeatFailures=5;d.nextOpenBotHeartbeat=d.openBotPresenceClock.ElapsedMilliseconds+120000;
                d.connectionQueue.Add(CheckTarget.ClaudeCli);
                d.connectionQueue.Add(CheckTarget.CodexDesktop);
                using(var pending=new CancellationTokenSource())
                {
                    d.active=pending;d.explicitCheckTarget=CheckTarget.CodexCli;d.explicitCheckOperation=pending;
                    d.RecheckAfterNetworkChange();
                    if(!pending.IsCancellationRequested||!d.reconnectReadOnlyChecks.Contains(CheckTarget.CodexCli))return false;
                    d.active=null;
                }
                // A second notification during the settle window must not
                // duplicate the interrupted check or lose read-only replay.
                d.RecheckAfterNetworkChange();
                if(d.connectionQueue.Count!=3||d.connectionQueue[0]!=CheckTarget.CodexCli||
                    d.connectionQueue[1]!=CheckTarget.ClaudeCli||d.connectionQueue[2]!=CheckTarget.CodexDesktop||
                    !d.reconnectReadOnlyChecks.Contains(CheckTarget.CodexCli)||d.queueNetworkSettleUntil<=d.codexRefreshClock.ElapsedMilliseconds)return false;
                d.DrainConnectionQueue();
                if(d.connectionQueue.Count!=3)return false;
                if(!d.RemoveQueuedCheck(CheckTarget.CodexCli)||d.reconnectReadOnlyChecks.Contains(CheckTarget.CodexCli))return false;
                TraceTest("Explicit interrupted CLI check requeues first without repair; opt-out removes it");
                if(d.claudeRefreshDue>d.claudeRefreshClock.ElapsedMilliseconds+10000||
                    d.claudeDesktopRefreshDue>d.claudeDesktopRefreshClock.ElapsedMilliseconds+10000||
                    d.nextOpenBotHeartbeat>d.openBotPresenceClock.ElapsedMilliseconds+10000||
                    (managed&&(d.codexRefreshDue>d.codexRefreshClock.ElapsedMilliseconds+10000||
                    d.desktopRefreshDue>d.desktopRefreshClock.ElapsedMilliseconds+10000)))return false;
                TraceTest("Network change revokes every authorization; managed mode: "+managed+
                    "; Codex CLI rearmed="+d.codexRecoveryPending+"; Codex Desktop rearmed="+d.desktopRecoveryPending+
                    "; Claude CLI rearmed="+d.claudeRecoveryPending+"; Claude Desktop watch retained="+(d.claudeDesktopWatchedRoute==route)+
                    "; OpenBot watch retained="+(d.openBotWatchedRoute==route));
                if(d.codexRecoveryPending!=managed||!d.claudeRecoveryPending||d.desktopRecoveryPending!=managed||
                    d.codexState.Route!=(managed?route:null)||d.claudeState.Route!=route||d.desktopVerifiedRoute!=(managed?route:null)||
                    d.claudeDesktopWatchedRoute!=route||d.openBotWatchedRoute!=route||
                    d.codexState.Guard.IsFresh()||d.claudeState.Guard.IsFresh()||d.desktopGuard.IsFresh()||
                    d.claudeDesktopGuard.IsFresh()||d.openBotGuard.IsFresh()||
                    d.CanOpenCli(d.codexState)||d.CanOpenCli(d.claudeState)||d.DesktopCanOpen()||d.CanOpenClaudeDesktop()||
                    d.codexOpen.Enabled||d.claudeOpen.Enabled||d.desktopHome.Enabled||d.claudeDesktopOpen.Enabled)return false;
                d.Invalidate("Route changed.");
                if(d.connectionQueue.Count!=0||d.queueNetworkSettleUntil!=0)return false;
                // The separate OpenBot route has its own explicit edit/stop.
                d.mode.Text="Manual";
                d.openBotManual.Checked=false;
                d.openBotWatchedRoute=route;
                if(!d.HasSystemProxyWatch())return false;
                d.openBotManual.Checked=true;
                d.openBotWatchedRoute=route;
                if(d.HasSystemProxyWatch())return false;
                TraceTest("OpenBot System-route monitoring is independent of the workspace route");
                d.ResetOpenBot();
                using(var simulated=new CancellationTokenSource())
                {
                    d.openBotOperation=simulated;d.openBotConnectionCheckInFlight=true;
                    d.ResetOpenBot(true);
                    if(!simulated.IsCancellationRequested||d.openBotInterruptedCheckDue==Int64.MaxValue)return false;
                    d.openBotConnectionCheckInFlight=false;d.openBotOperation=null;
                    if(!d.ResumeInterruptedOpenBotCheck()||d.openBotInterruptedCheckDue==Int64.MaxValue)return false;
                    d.ResetOpenBot();
                    if(d.openBotInterruptedCheckDue!=Int64.MaxValue)return false;
                }
                using(var userCancelled=new CancellationTokenSource())
                {
                    d.openBotOperation=userCancelled;d.openBotConnectionCheckInFlight=true;userCancelled.Cancel();
                    d.ResetOpenBot(true);
                    d.openBotOperation=null;d.openBotConnectionCheckInFlight=false;
                    if(d.openBotInterruptedCheckDue!=Int64.MaxValue)return false;
                }
                using(var otherAction=new CancellationTokenSource())
                {
                    d.openBotOperation=otherAction;
                    d.ResetOpenBot(true);
                    d.openBotOperation=null;
                    if(d.openBotInterruptedCheckDue!=Int64.MaxValue)return false;
                }
                TraceTest("Interrupted explicit OpenBot check is retained; cancelled checks, Open and catalog are not");
                TraceTest("An explicit route edit or monitoring stop removes retained intent");
                if(d.codexRecoveryPending||d.claudeRecoveryPending||d.desktopRecoveryPending||
                    d.codexState.Route!=null||d.claudeState.Route!=null||d.desktopVerifiedRoute!=null||
                    d.claudeDesktopWatchedRoute!=null||d.openBotWatchedRoute!=null)return false;
            }
            return true;
        }
        private static bool ManagedPreviewSmokeTest()
        {
            TraceTest("Managed lifecycle production default and opt-out policy");
            if(!ResolveManagedCliPreview(false,null,null)||ResolveManagedCliPreview(true,null,null)||ResolveManagedCliPreview(false,"0",null)||!ResolveManagedCliPreview(false,"0",true)||ResolveManagedCliPreview(false,"1",false))return false;
            TraceTest("Managed preview isolation and cancellation fixture");
            TraceTest("Managed preview fixture: constructing Dashboard");
            using(var d=new Dashboard(true,null,null,null,null,true))
            {
                TraceTest("Managed preview fixture: Dashboard constructed");
                d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-2000,-2000);
                TraceTest("Managed preview fixture: calling Show");
                d.Show();TraceTest("Managed preview fixture: Show returned");
                Application.DoEvents();TraceTest("Managed preview fixture: DoEvents returned");
                d.ShowPage("Home");TraceTest("Managed preview fixture: Home selected");
                if(!d.ToolActionsMatchTheirClientRows()||!d.codexDisconnect.Visible||d.codexDisconnect.Enabled)return false;
                d.language.SelectedIndex=UiLanguage.Index("fa");
                if(d.codexDisconnect.Text!="توقف CLI لانچر"||d.desktopStopMonitoring.Text!="توقف بررسی دسکتاپ")return false;
                d.tool.SelectedIndex=1;d.Size=new Size(820,600);
                d.claudeDesktopInventoryEvidence=String.Concat(System.Linq.Enumerable.Repeat("Synthetic desktop diagnostic entry for validating narrow workspace overflow. ",16));
                d.SetClaudeInstallOutcome(String.Concat(System.Linq.Enumerable.Repeat(d.L(WinGetProxyOptionBlocked)+" ",8)),false);
                d.RenderUpdate();Application.DoEvents();
                var claudeHome=(WorkspacePage)d.pages["Home"];
                TraceTest("Claude independent progress and launch gate fixtures");
                d.BeginActivity("claude",true,"Checking environment");d.SetActivityProgress(3,6,false);
                if(!d.progress.Visible||d.progress.Value!=3||d.homeActivityOwner.Text!="Claude Code"||d.anthropicActions.Controls.OfType<WorkspaceProgress>().Any())return false;
                d.EndActivity("Cancelled");if(d.progress.Visible)return false;
                using(var progressFixture=new CancellationTokenSource())
                {
                    d.claudeDesktopInventoryOperation=progressFixture;
                    try
                    {
                        d.SetClaudeDesktopStep(4,"Checking Windows network access");Application.DoEvents();
                        TraceTest("Claude Desktop shared Home slot: visible="+d.progress.Visible+"; step="+d.progress.Value+"; same layout="+(d.progress.Parent==d.anthropicActions.Parent)+"; below tools="+(d.progress.Top>=d.anthropicActions.Bottom));
                        if(!d.progress.Visible||d.progress.Value!=4||d.sourceText[d.homeActivityOwner]!="Claude Desktop"||d.progress.Parent!=d.anthropicActions.Parent||d.progress.Top<d.anthropicActions.Bottom)return false;
                        d.BeginActivity("claude",true,"Checking environment");d.SetActivityProgress(2,6,false);
                        if(!d.progress.Visible||d.progress.Value!=2||d.sourceText[d.homeActivityOwner]!="Claude Code")return false;
                        d.EndActivity("Cancelled");
                        if(!d.progress.Visible||d.progress.Value!=4||d.sourceText[d.homeActivityOwner]!="Claude Desktop")return false;
                        d.ShowPage("Clients");if(!d.claudeDesktopClientsBar.Visible||d.claudeDesktopClientsBar.Value!=4)return false;
                    }
                    finally{d.claudeDesktopInventoryOperation=null;d.ShowPage("Home");}
                    if(d.progress.Visible)return false;
                }
                long desktopTime=0;var claudeLease=new RouteSessionGuard(120000,()=>desktopTime);const string claudeId="Claude_pzs8sxrjxfjjc!Claude";
                if(ClaudeDesktopNetworkReady(claudeId,claudeLease,"success","System")||!claudeLease.TryComplete(claudeLease.Begin()))return false;
                if(!ClaudeDesktopNetworkReady(claudeId,claudeLease,"success","System")||ClaudeDesktopNetworkReady(claudeId,claudeLease,"warning","System")||ClaudeDesktopNetworkReady(claudeId,claudeLease,"error","System")||ClaudeDesktopNetworkReady(claudeId,claudeLease,"success","Manual"))return false;
                desktopTime=120001;if(ClaudeDesktopNetworkReady(claudeId,claudeLease,"success","System"))return false;
                if(!d.anthropicActions.Visible||!d.ToolActionsMatchTheirClientRows()||!claudeHome.ScrollRailVisible||claudeHome.ScrollRange<=0)return false;
                int[] toolRows=d.anthropicActions.GetRowHeights();
                if(toolRows[3]<=d.claudeDisconnect.Height+6||d.claudeDisconnect.Height>d.claudeCheck.Height||
                    d.claudeDesktopStopMonitoring.Height>d.claudeDesktopInventoryButton.Height)return false;
                claudeHome.SetOffset(Int32.MaxValue);
                if(claudeHome.ScrollOffset!=claudeHome.ScrollRange)return false;
                claudeHome.SetOffset(0);
                d.claudeDesktopInventoryEvidence="Connection not verified";d.claudeState.Reset();
                d.language.SelectedIndex=UiLanguage.Index("en");d.tool.SelectedIndex=0;
                if(d.anthropicActions.GetRow(d.claudeDesktopInventoryButton)!=0||d.anthropicActions.GetRow(d.claudeCheck)!=2||d.claudeDesktopClientsCheck.Parent==null||d.claudeDesktopClientsOpen.Parent==null||d.claudeDesktopClientsState.Parent==null)return false;
                var route=new RouteProfile(null);
                foreach(var state in new[]{d.codexState,d.claudeState})
                {
                    state.Route=route;state.Exe="synthetic.exe";state.Auth=true;
                    state.Doctor=state==d.codexState;
                    if(!state.Guard.TryComplete(state.Guard.Begin()))return false;
                }
                d.RenderUpdate();
                if(!d.codexOpen.Enabled||!d.claudeOpen.Enabled||!d.codexDisconnect.Enabled)return false;
                d.claudeState.Auth=false;d.RenderUpdate();
                if(d.claudeOpen.Enabled||!d.codexOpen.Enabled)return false; // unconfirmed sign-in never authorizes launch
                d.tool.SelectedIndex=1;d.claudeState.Stage="Sign-in unconfirmed";d.RenderUpdate();
                if(!d.missingClientSetup.Visible||d.claudeOpen.Enabled)return false;
                d.ShowPage("Connection");d.RenderUpdate();
                if(!d.claudeSetupDetails.Visible||d.launch.Enabled)return false;
                d.ShowPage("Home");
                d.claudeState.Stage="Network checks passed";d.claudeState.Auth=true;d.tool.SelectedIndex=0;d.RenderUpdate();
                d.ScheduleCodexRecovery("synthetic transient");
                if(!d.codexRecoveryPending||d.codexRecoveryAttempts!=1||d.codexRefreshDue<=d.codexRefreshClock.ElapsedMilliseconds)return false;
                d.StopCodexRefresh();
                d.ScheduleClaudeRefresh();
                if(d.claudeRecoveryPending||d.claudeRefreshDue<=d.claudeRefreshClock.ElapsedMilliseconds)return false;
                long claudeGeneration;
                if(!d.claudeState.Guard.TryCaptureFresh(out claudeGeneration)||!d.claudeState.Guard.TryRevoke(claudeGeneration))return false;
                d.ScheduleClaudeRecovery("synthetic transient");
                if(!d.claudeRecoveryPending||d.claudeRecoveryAttempts!=1||d.claudeRefreshDue<=d.claudeRefreshClock.ElapsedMilliseconds)return false;
                d.RenderUpdate();
                if(d.claudeCheck.StatusTone!="warning"||d.claudeOpen.Enabled||!d.codexOpen.Enabled||d.claudeStateText.Text!=d.L("Connection not verified"))return false;
                d.StopClaudeRefresh();
                if(!d.claudeState.Guard.TryComplete(d.claudeState.Guard.Begin()))return false;
                d.claudeState.Stage="Network checks passed";
                d.desktopVerifiedRoute=route;
                if(!d.desktopGuard.TryComplete(d.desktopGuard.Begin()))return false;
                d.ScheduleDesktopRecovery("synthetic transient");
                if(!d.desktopRecoveryPending||d.desktopRecoveryAttempts!=1||d.desktopRefreshDue<=d.desktopRefreshClock.ElapsedMilliseconds)return false;
                d.LoseDesktopReadiness("synthetic stop","neutral");
                if(d.desktopRecoveryPending||d.desktopRecoveryAttempts!=0||d.desktopVerifiedRoute!=null)return false;
                d.claudeState.Auth=false;d.claudeState.WebsiteWarning=true;d.claudeState.Status="claude.ai HTTP 403; API host responded. CLI account/model access unverified.";d.RenderUpdate();
                if(d.claudeOpen.Enabled||!d.codexOpen.Enabled||d.claudeStateText.Text!=d.L("claude.ai HTTP 403; API host responded. CLI account/model access unverified."))return false;
                d.claudeState.Auth=true;d.RenderUpdate();if(d.claudeOpen.Enabled||d.claudeDisconnect.Enabled)return false; // a denied idle check offers neither Open nor Stop
                TraceTest("Reported Claude warning rows and sidebar at Persian compact and wide sizes");
                d.tool.SelectedIndex=1;d.language.SelectedIndex=UiLanguage.Index("fa");
                d.claudeDesktopTone="warning";d.claudeDesktopVerifiedId="Claude_pzs8sxrjxfjjc!Claude";
                d.claudeDesktopInventoryEvidence="claude.ai HTTP 403; API host responded. Desktop session/model access unverified.";
                foreach(var testSize in new[]{new Size(820,600),new Size(1350,900)})
                {
                    d.Size=testSize;d.RenderUpdate();d.PerformLayout();Application.DoEvents();
                    var card=d.anthropicActions;var cli=d.claudeStateText;var desk=d.claudeDesktopInventoryLabel;
                    bool bottomClear=cli.Bottom<=card.ClientSize.Height-card.Padding.Bottom&&desk.Bottom<d.claudeCheck.Top;
                    TraceTest("Claude "+testSize.Width+"px: CLI evidence bottom="+cli.Bottom+"; card bottom="+card.ClientSize.Height+"; safe="+bottomClear);
                    if(!bottomClear||cli.Height<cli.Font.Height||desk.Height<desk.Font.Height||d.claudeDesktopStopMonitoring.Enabled||
                        d.claudeDesktopOpen.Enabled||d.claudeOpen.Enabled||d.claudeDisconnect.Enabled||!d.ToolActionsMatchTheirClientRows())return false;
                }
                var brandControl=d.Controls.Find("LauncherSidebarMark",true).Single();
                if(brandControl.BackColor!=Color.Transparent)return false;
                d.language.SelectedIndex=UiLanguage.Index("en");d.tool.SelectedIndex=0;
                d.claudeDesktopTone="neutral";d.claudeDesktopVerifiedId=null;
                d.claudeState.WebsiteWarning=false;d.RenderUpdate();if(!d.claudeOpen.Enabled)return false;
                // A pending termination must block only that client's check and launch.
                // Directly inspect route controls: a rendered empty job would complete immediately.
                d.codexState.DisconnectPending=true;
                d.RenderRouteInput();
                if(d.daily.Enabled||d.scan.Enabled||d.CanOpenCli(d.codexState)||!d.CanOpenCli(d.claudeState)||!d.MayHaveOwnedCliProcesses())return false;
                d.codexState.DisconnectPending=false;
                d.RenderRouteInput();
                if(!d.daily.Enabled||!d.scan.Enabled||!d.CanOpenCli(d.codexState))return false;
                // With no remaining job, the same timer path completes termination.
                // Its status update may render controls synchronously; it must not re-enter observation.
                d.codexState.Reset();d.codexState.DisconnectPending=true;
                d.RenderRouteInput();
                d.RefreshOwnedCliControls();
                if(d.refreshingOwnedCliControls||d.codexState.DisconnectPending||!d.daily.Enabled||!d.scan.Enabled||d.CanOpenCli(d.codexState)||!d.CanOpenCli(d.claudeState)||!d.codexState.Session.StartsWith("All launcher-owned CLI processes ended"))return false;
                d.codexState.Route=route;d.codexState.Exe="synthetic.exe";d.codexState.Auth=d.codexState.Doctor=true;
                if(!d.codexState.Guard.TryComplete(d.codexState.Guard.Begin()))return false;
                d.codexState.Guard.Invalidate();d.ScheduleCodexRecovery("synthetic split readiness");
                d.RenderUpdate();
                if(d.codexOpen.Enabled||!d.codexDisconnect.Enabled||!d.claudeOpen.Enabled||((WorkspaceButton)d.daily).StatusTone!="warning")return false;
                using(var other=new CancellationTokenSource())
                {
                    d.active=other;d.BeginActivity("claude",true,"Synthetic Claude check");
                    d.RenderUpdate();if(!d.codexDisconnect.Enabled)return false;
                    int generation=d.DisconnectGeneration("codex");
                    d.DisconnectOwnedCli("codex",true);
                    if(other.IsCancellationRequested||d.codexRecoveryPending||d.codexState.Route!=null||d.codexRefreshDue!=Int64.MaxValue||d.DisconnectGeneration("codex")!=generation+1||!d.claudeState.Guard.IsFresh()||d.claudeState.Route!=route)return false;
                    d.EndActivity("Synthetic check finished");d.active=null;
                }
                d.managedPendingLaunch="codex";d.launchPending=true;d.RenderUpdate();
                if(!d.codexDisconnect.Enabled)return false;
                int pendingGeneration=d.DisconnectGeneration("codex");
                d.DisconnectOwnedCli("codex",true);
                if(d.DisconnectGeneration("codex")==pendingGeneration||!d.claudeState.Guard.IsFresh())return false;
                d.managedPendingLaunch=null;d.launchPending=false;d.RenderUpdate();
                d.chooseClaude.PerformClick();Application.DoEvents();
                if(d.codexDisconnect.Visible||!d.claudeDisconnect.Visible||!d.claudeDesktopInventoryButton.Visible||d.claudeDesktopInventoryButton.Parent!=d.anthropicActions||d.claudeDesktopOpen.Parent!=d.anthropicActions||d.anthropicActions.GetRow(d.claudeDesktopInventoryButton)!=0||d.anthropicActions.GetRow(d.claudeCheck)!=2)return false;
                // Desktop monitoring controls cancel only their own operations.
                d.claudeDesktopVerifiedId="Claude_pzs8sxrjxfjjc!Claude";
                var desktopRoute=new RouteProfile(null);
                d.desktopRegistration="OpenAI.Codex_2p2nqsd0c76g0!App";
                if(!d.desktopGuard.TryComplete(d.desktopGuard.Begin()))return false;
                d.RecordDesktopNetworkSuccess(desktopRoute);
                using(var claudeDesktopCheck=new CancellationTokenSource())
                {
                    d.claudeDesktopInventoryOperation=claudeDesktopCheck;
                    d.StopClaudeDesktopMonitoring();
                    if(!claudeDesktopCheck.IsCancellationRequested||d.claudeDesktopVerifiedId!=null||!d.claudeDesktopMonitoringStopped||!d.desktopGuard.IsFresh()||d.desktopVerifiedRoute!=desktopRoute||!d.claudeState.Guard.IsFresh())return false;
                    d.claudeDesktopInventoryOperation=null;
                }
                using(var codexDesktopCheck=new CancellationTokenSource())
                using(var claudeDesktopCheck=new CancellationTokenSource())
                {
                    d.desktopRefresh=codexDesktopCheck;d.claudeDesktopInventoryOperation=claudeDesktopCheck;
                    d.StopDesktopMonitoring();
                    if(!codexDesktopCheck.IsCancellationRequested||claudeDesktopCheck.IsCancellationRequested||d.desktopGuard.IsFresh()||!d.codexDesktopMonitoringStopped||!d.claudeState.Guard.IsFresh())return false;
                    d.desktopRefresh=null;d.claudeDesktopInventoryOperation=null;
                }
                d.DisconnectOwnedCli("claude",true);
                if(d.claudeState.Guard.IsFresh()||d.claudeOpen.Enabled||d.claudeDisconnect.Enabled)return false;
                d.Close();return true;
            }
        }
        private static bool HomeContainsButtonText(Control root,string text)
        {
            if(root==null)return false;
            foreach(Control child in root.Controls)
            {
                if(child is Button&&String.Equals(child.Text,text,StringComparison.Ordinal))return true;
                if(HomeContainsButtonText(child,text))return true;
            }
            return false;
        }
        private static bool UserActionSmokeTest()
        {
            int check=0,checkAndLaunch=0,open=0,graphical=0,desktopChecks=0;
            using(var d=new Dashboard(true,delegate(bool run){if(run)checkAndLaunch++;else check++;},delegate{open++;},delegate{graphical++;},delegate{desktopChecks++;}))
            {
                d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-2000,-2000);
                TraceTest("Show window");
                d.Show();Application.DoEvents();d.ShowPage("Home");
                if(HomeContainsButtonText(d.pages["Home"],"Diagnostic details")||HomeContainsButtonText(d.pages["Home"],"Advanced settings")||HomeContainsButtonText(d.pages["Home"],"Switch theme"))return false;
                if(d.anthropicActions.RowCount!=4||d.anthropicActions.GetRow(d.claudeDesktopInventoryButton)!=0||d.anthropicActions.GetRow(d.claudeCheck)!=2)return false;
                if(d.claudeDesktopClientsCheck.Parent==null||d.claudeDesktopClientsOpen.Parent==null||d.claudeDesktopClientsCheck.Enabled||d.claudeDesktopClientsOpen.Enabled)return false;
                TraceTest("Window shown");
                d.Size=new Size(1920,1080);d.PerformLayout();Application.DoEvents();
                if(((WorkspacePage)d.pages["Home"]).ContentWidth>900||d.daily.Width>900||d.chooseCodex.Width>450||d.chooseClaude.Width>450)return false;
                d.Size=new Size(820,600);d.PerformLayout();Application.DoEvents();
                if(((WorkspacePage)d.pages["Home"]).ContentWidth>d.pages["Home"].ClientSize.Width)return false;
                d.Size=new Size(1100,740);d.PerformLayout();Application.DoEvents();
                if(d.smallWindowIcon==null||d.largeWindowIcon==null||SendMessage(d.Handle,0x007F,IntPtr.Zero,IntPtr.Zero)!=d.smallWindowIcon.Handle||SendMessage(d.Handle,0x007F,new IntPtr(1),IntPtr.Zero)!=d.largeWindowIcon.Handle)return false;
                if(!d.ShowIcon||d.Icon==null||!d.daily.Visible||d.scan.Visible||!d.daily.Enabled||d.mode.Visible||!d.folder.Visible||d.tool.Visible)return false;
                if(!d.chooseCodex.Visible||!d.chooseClaude.Visible||!d.chooseCodex.SelectedClient||d.chooseClaude.SelectedClient||!d.desktopHome.Visible||d.desktopHome.Enabled||!d.desktopHelp.AutoSize||d.desktopHome.AccessibleName!="Open Codex Desktop")return false;
                d.ShowPage("Settings");d.ShowSettingsSection("Connection");Application.DoEvents();
                if(!d.mode.Visible||d.folder.Visible||d.proxy.Visible||!d.save.Visible)return false;
                TraceTest("Route setting guidance stays below rounded controls");
                foreach(string routeLanguage in new[]{"fa","en"})
                {
                    d.SetLanguage(routeLanguage);
                    foreach(string routeMode in new[]{"System","Direct","Manual"})
                    {
                        d.mode.SelectedItem=routeMode;
                        d.routeHint.Parent.PerformLayout();Application.DoEvents();
                        Control lastFieldRow=routeMode=="Manual"?d.proxyRouteRow:d.mode.Parent;
                        int gap=d.routeHint.Top-lastFieldRow.Bottom;
                        TraceTest("Route hint gap "+routeLanguage+"/"+routeMode+": "+gap);
                        if(!d.routeHint.Visible||gap<4||(routeMode=="Manual"&&(!d.proxy.Visible||d.proxy.BorderStyle!=BorderStyle.None)))return false;
                    }
                }
                d.mode.SelectedItem="System";d.ShowPage("Home");Application.DoEvents();
                if(d.mode.Visible||!d.folder.Visible)return false;
                var toolGrid=d.desktopCheck.Parent as TableLayoutPanel;
                if(toolGrid==null||toolGrid.RowCount!=4||toolGrid.ColumnCount!=3||d.claudeCheck.Visible)return false;
                foreach(string lang in new[]{"fa","en"})
                {
                    d.SetLanguage(lang);Application.DoEvents();
                    var field=d.folder.Parent as WorkspacePathField;
                    if(field==null||d.folder.BorderStyle!=BorderStyle.None||d.folder.RightToLeft!=RightToLeft.No||Math.Abs(d.folder.Top*2+d.folder.Height-field.ClientSize.Height)>2)return false;
                    if(Math.Abs(field.Height-d.browse.Height)>2||!((WorkspaceCombo)d.mode).StyledRoute||((WorkspaceCombo)d.mode).DisplayRtl!=(lang=="fa"))return false;
                    foreach(int row in new[]{0,2})
                    {
                        Control caption=toolGrid.GetControlFromPosition(0,row),checkButton=toolGrid.GetControlFromPosition(1,row),openButton=toolGrid.GetControlFromPosition(2,row);
                        if(caption==null||checkButton==null||openButton==null||checkButton.Top!=openButton.Top||
                            Math.Abs((caption.Top+caption.Height/2)-(checkButton.Top+checkButton.Height/2))>4||
                            checkButton.Bounds.IntersectsWith(openButton.Bounds)||checkButton.Width<90||openButton.Width<90)return false;
                    }
                }

                TraceTest("OpenBot has bounded cancellation and timeout with a blocked worker");
                var blockedBotProbe=new TaskCompletionSource<OpenBotDesktop>();
                using(var cancelledBot=new CancellationTokenSource())
                {
                    cancelledBot.Cancel();
                    try{AwaitOpenBotCheck(blockedBotProbe.Task,cancelledBot.Token,45000).GetAwaiter().GetResult();return false;}
                    catch(OperationCanceledException){}
                }
                try{AwaitOpenBotCheck(blockedBotProbe.Task,CancellationToken.None,10).GetAwaiter().GetResult();return false;}
                catch(TimeoutException){}
                blockedBotProbe.SetResult(null);
                TraceTest("OpenBot is independent of both desktop and CLI selections");
                d.chooseOpenBot.PerformClick();Application.DoEvents();
                if(!d.chooseOpenBot.SelectedClient||d.chooseClaude.SelectedClient||d.chooseCodex.SelectedClient||
                    !d.openBotActions.Visible||d.openBotOpen.Enabled||d.openBotCheck.Enabled||d.openBotCatalog.Visible||d.openBotManual.Visible||d.openBotBrowse.Visible||
                    d.folder.Visible||!d.openBotProjectPanel.Visible||!d.openBotFolder.Visible||!d.openBotFolder.ReadOnly||
                    !d.openBotProjectBrowse.Visible||d.openAiActions.Visible||d.anthropicActions.Visible)return false;
                string legacyFolder=d.folder.Text;
                d.openBotFolder.Text=Path.Combine(Path.GetTempPath(),"VDL OpenBot QA");
                if(d.folder.Text!=legacyFolder)return false;
                foreach(string layoutLanguage in new[]{"fa","en"})
                {
                    d.SetLanguage(layoutLanguage);Application.DoEvents();
                    if(d.openBotFolder.RightToLeft!=RightToLeft.No||d.openBotProjectBrowse.Text!=d.L("Browse")||
                        !(d.openBotFolder.Parent is WorkspacePathField)||Math.Abs(d.openBotProjectBrowse.Height-d.openBotFolder.Parent.Height)>2)return false;
                }
                var homeGrid=(TableLayoutPanel)d.openBotActions.Parent;
                if(homeGrid.GetRow(d.homeActivityRow)<=homeGrid.GetRow(d.openAiActions)||
                    homeGrid.GetRow(d.homeActivityRow)<=homeGrid.GetRow(d.anthropicActions)||
                    homeGrid.GetRow(d.openBotProgressRow)<=homeGrid.GetRow(d.openBotActions))return false;
                TraceTest("OpenBot card status and cancel parity");
                if(OpenBotCheckCaption(false,true,true,"success","")!="Network connected"||
                    OpenBotCheckCaption(true,true,false,"busy","")!="Connecting…"||
                    OpenBotCheckCaption(true,false,false,"busy","")!="Cancel"||
                    OpenBotCheckCaption(false,true,false,"warning","")!="Not verified"||
                    OpenBotCheckCaption(false,true,false,"error","")!="Connection failed"||
                    OpenBotCheckCaption(false,true,false,"neutral","Cancelled")!="Check connection"||
                    OpenBotCheckCaption(false,true,false,"neutral","")!="Check connection"||
                    d.openBotActions.ColumnCount!=d.openAiActions.ColumnCount)return false;
                TraceTest("OpenBot uses a transient horizontal progress row, without changing the legacy row");
                if(d.openBotProgressBar.Visible||((WorkspacePage)d.pages["Home"]).PersistentRail)return false;
                using(var indicatorOperation=new CancellationTokenSource())
                {
                    d.openBotOperation=indicatorOperation;
                    d.RenderWorkspaceState();Application.DoEvents();
                    d.ShowOpenBotCheckStep(false,OpenBotCheckStep.VerifyPublisher);
                    d.ShowOpenBotCheckStep(false,OpenBotCheckStep.FindInstallation);
                    if(!d.openBotProgressBar.Visible||d.openBotProgressBar.Indeterminate||d.openBotProgressBar.Value!=1||
                        d.openBotProgressBar.Parent!=d.openBotActions.Parent||d.openBotProgressBar.Top<d.openBotActions.Bottom||
                        d.progress.Visible||d.openBotProgressElapsed.Text!="00:00")return false;
                    d.openBotOperation=null;
                }
                d.RenderWorkspaceState();
                if(d.openBotProgressBar.Visible||d.openBotProgressRow.Visible)return false;
                if(d.chooseOpenBot.Parent!=d.chooseClaude.Parent||d.chooseOpenBot.Bounds.IntersectsWith(d.chooseClaude.Bounds)||
                    Math.Abs(d.chooseOpenBot.Width-d.chooseCodex.Width)>3)return false;
                d.ShowPage("Settings");d.ShowSettingsSection("Connection");Application.DoEvents();
                if(!d.openBotSettings.Visible||!d.openBotManual.Visible||d.openBotCatalog.Visible||!d.openBotBrowse.Visible)return false;
                foreach(string openBotTheme in new[]{"Light","Dark"})
                {
                    d.theme.SelectedItem=openBotTheme;
                    foreach(CheckBox option in new[]{d.openBotManual})
                    {
                        option.Checked=true;Application.DoEvents();
                        if(!(option is WorkspaceCheckBox)||!option.Enabled||option.Width<32||option.Height<13)return false;
                        using(var on=new Bitmap(option.Width,option.Height))
                        using(var disabled=new Bitmap(option.Width,option.Height))
                        {
                            var area=new Rectangle(Point.Empty,option.Size);
                            option.DrawToBitmap(on,area);
                            option.Enabled=false;option.DrawToBitmap(disabled,area);
                            var bg=option.BackColor;
                            if(on.GetPixel(0,0).ToArgb()!=bg.ToArgb()||disabled.GetPixel(0,0).ToArgb()!=bg.ToArgb())return false;
                            int ink=0,disabledInk=0;
                            for(int x=4;x<area.Width-3;x++)for(int y=2;y<area.Height-2;y++)
                            {
                                var c=on.GetPixel(x,y);var dc=disabled.GetPixel(x,y);
                                if(Math.Abs(c.GetBrightness()-bg.GetBrightness())>0.25f)ink++;
                                if(Math.Abs(dc.GetBrightness()-bg.GetBrightness())>0.25f)disabledInk++;
                            }
                            TraceTest("OpenBot option "+openBotTheme+" contrast: "+ink+"/"+disabledInk);
                            if(ink<20||disabledInk<20)return false;
                        }
                        option.Enabled=true;option.Checked=false;
                    }
                }
                d.openBotRunning=true;
                d.ResetOpenBot();d.ShowPage("Home");
                foreach(string checkLanguage in new[]{"en","fa"})
                {
                    d.SetLanguage(checkLanguage);d.RenderWorkspaceState();
                    // Process presence is useful evidence, but it must not render as verified network status.
                    if(d.openBotCheck.Text!=d.L("Check connection")||d.openBotState.Text!=d.L("OpenBot is running.")||
                        !Equals(d.openBotState.Tag,"muted")||d.openBotCheck.StatusTone!="neutral"||
                        d.openBotRoute!=null||!d.OpenBotVisibleEvidence().Contains("Model access not tested"))return false;
                }
                d.SetLanguage("en");
                if(!OpenBotNetworkReceiptFresh(100,120099)||OpenBotNetworkReceiptFresh(100,120100)||OpenBotNetworkReceiptFresh(-1,0)||OpenBotNetworkReceiptFresh(100,99))return false;
                d.openBotNetworkVerifiedAt=d.openBotPresenceClock.ElapsedMilliseconds;
                if(!d.openBotGuard.TryComplete(d.openBotGuard.Begin()))return false;
                d.openBotTone="success";d.RenderWorkspaceState();
                if(d.openBotCheck.StatusTone!="success"||d.openBotCheck.Text!=d.L("Network connected")||
                    !Equals(d.openBotState.Tag,"success-text")||d.openBotCatalog.StatusTone!="neutral"||
                    d.openBotCatalog.Text!="OpenRouter"||d.openBotProgressBar.Visible)return false;
                d.ResetOpenBot();
                d.SetOpenBotOutcome(true,"success","OpenRouter catalog reachable");
                if(!d.openBotCatalogGuard.TryComplete(d.openBotCatalogGuard.Begin()))return false;
                d.RenderWorkspaceState();
                if(d.openBotCheck.StatusTone=="success"||d.openBotState.Text!=d.L("OpenBot is running.")||
                    !Equals(d.openBotState.Tag,"muted")||d.openBotCatalog.StatusTone!="success")return false;
                d.ResetOpenBot();
                d.openBotRunning=false;
                d.ShowPage("Connection");
                if(!d.openBotDiagnostics.Visible||!d.openBotCatalog.Visible||d.openBotManual.Visible||d.clientDiagnostics.Visible||d.clientSummary.Visible||
                    ((WorkspacePage)d.pages["Connection"]).PersistentRail||d.openBotDiagnosticBar.Visible)return false;
                using(var indicatorOperation=new CancellationTokenSource())
                {
                    d.openBotOperation=indicatorOperation;d.openBotCheckingCatalog=true;d.RenderWorkspaceState();
                    d.ShowOpenBotCheckStep(true,OpenBotCheckStep.ProbeNetwork);
                    if(!d.openBotDiagnosticBar.Visible||d.openBotDiagnosticBar.Indeterminate||d.openBotDiagnosticBar.Value!=4||d.openBotProgressBar.Visible)return false;
                    d.openBotOperation=null;d.openBotCheckingCatalog=false;
                }
                d.RenderWorkspaceState();
                d.ShowPage("Home");d.chooseClaude.PerformClick();
                if(d.openBotActions.Visible||d.openBotProjectPanel.Visible||!d.anthropicActions.Visible||!d.folder.Visible||
                    ((WorkspacePage)d.pages["Connection"]).PersistentRail)return false;
                d.chooseCodex.PerformClick();
                d.desktopHome.PerformClick();if(graphical!=0||checkAndLaunch!=0||open!=0||d.codexOpen.Enabled)return false;
                d.desktopCheck.PerformClick();if(desktopChecks!=1||graphical!=0||checkAndLaunch!=0||open!=0)return false;
                d.ShowPage("Connection");d.desktopDetailsCheck.PerformClick();if(desktopChecks!=2||graphical!=0||checkAndLaunch!=0||open!=0)return false;d.ShowPage("Home");
                d.chooseClaude.PerformClick();if(d.tool.Text!="Claude Code CLI"||d.chooseCodex.SelectedClient||!d.chooseClaude.SelectedClient||d.desktopHome.Visible||d.daily.Visible||!d.claudeCheck.Visible)return false;
                d.chooseCodex.PerformClick();if(d.tool.Text!="Codex CLI"||!d.chooseCodex.SelectedClient||d.chooseClaude.SelectedClient)return false;
                d.theme.SelectedItem="Light";if(d.theme.Text!="Light")return false;
                TraceTest("VDL display name remains invariant across languages and themes");
                foreach(string code in UiLanguage.LanguageCodes())
                {
                    d.SetLanguage(code);
                    if(d.navTitle.Text!="VDL"||!d.Text.StartsWith("VDL | ",StringComparison.Ordinal)||d.navTitle.RightToLeft!=RightToLeft.No)return false;
                }
                d.SetLanguage("en");
                TraceTest("VDL wordmark palette and layout");
                var brandRow=d.Controls.Find("VDLBrandRow",true).Single();
                var brandMark=d.Controls.Find("LauncherSidebarMark",true).Single();
                foreach(string palette in new[]{"Dark","Light"})
                {
                    d.theme.SelectedItem=palette;d.PerformLayout();Application.DoEvents();
                    if(d.navTitle.Left<brandMark.Right||d.navTitle.Right>brandRow.ClientSize.Width||TextRenderer.MeasureText("VDL",d.navTitle.Font).Width>d.navTitle.Width)return false;
                    if(!SystemInformation.HighContrast&&(d.navTitle.ForeColor!=(palette=="Dark"?Color.FromArgb(184,231,209):Color.FromArgb(33,91,75))||brandRow.BackColor!=(palette=="Dark"?Color.FromArgb(38,40,44):WorkspaceLight.Rail)))return false;
                }
                TraceTest("Original charcoal palette remains independent of icon tile");
                d.theme.SelectedItem="Dark";d.ShowPage("Home");Application.DoEvents();
                if(!SystemInformation.HighContrast)
                {
                    if(d.BackColor!=Color.FromArgb(25,27,30)||d.navigation["Home"].Parent.BackColor!=Color.FromArgb(38,40,44)||d.navigation["Home"].BackColor!=Color.FromArgb(48,65,69)||d.navigation["Connection"].BackColor!=Color.FromArgb(38,40,44)||d.openAiActions.BackColor!=Color.FromArgb(38,40,44))throw new InvalidOperationException("Original charcoal palette mismatch.");
                }
                d.theme.SelectedItem="Light";
                TraceTest("Light palette across all pages");
                if(!SystemInformation.HighContrast)
                {
                    TraceTest("Light palette navigation rail");
                    if(d.navigation["Home"].Parent.BackColor!=WorkspaceLight.Rail||d.navigation["Home"].BackColor!=WorkspaceLight.Selected)throw new InvalidOperationException("Light navigation palette mismatch.");
                    TraceTest("Light palette provider card and action");
                    if(d.openAiActions.BackColor!=WorkspaceLight.Card||d.desktopCheck.ForeColor!=WorkspaceLight.Muted)throw new InvalidOperationException("Light provider card or action color mismatch.");
                }
                foreach(string lang in new[]{"fa","en"})
                {
                    d.SetLanguage(lang);
                    foreach(string page in new[]{"Home","Connection","Clients","Settings"})
                    {
                        TraceTest("Light palette "+lang+" "+page);
                        d.ShowPage(page);Application.DoEvents();
                        if(!SystemInformation.HighContrast&&(d.pages[page].BackColor!=WorkspaceLight.Canvas||!d.VerifyLightSurfaces(d.pages[page])))throw new InvalidOperationException("Light page surface mismatch: "+lang+" "+page);
                    }
                }
                TraceTest("Restore dark palette after localization matrix");
                d.ShowPage("Home");d.theme.SelectedItem="Dark";if(d.theme.Text!="Dark")return false;
                TraceTest("Manual route invalidation and recovery");
                d.mode.SelectedItem="Manual";if(d.daily.Enabled||d.desktopHome.Enabled)return false;d.desktopHome.PerformClick();if(graphical!=0||desktopChecks!=2)return false;d.proxy.Text="http://127.0.0.1:8080";if(!d.daily.Enabled)return false;d.mode.SelectedItem="System";
                TraceTest("Connection fault state and localized evidence");
                d.status.Text="Synthetic fault";d.Stage(0,"Check failed");if(d.readinessSummary.Text!="Review check results"||d.connectionTone!="error"||d.codexStateText.Text!="Synthetic fault")return false;d.Invalidate("Synthetic invalidation");
                TraceTest("Manual connection check action");
                d.daily.PerformClick();d.ShowPage("Connection");if(!d.scan.Visible||!d.scan.Enabled||d.scan.Text!="Connect"||!d.desktopActionHeading.Visible||d.cliActionHeading.Text!="Codex CLI"||!d.desktopDetailsCheck.Visible||!d.desktopDetailsOpen.Visible)return false;d.scan.PerformClick();
                TraceTest("Diagnostic result mirror");
                d.status.Text="Synthetic result";if(d.diagnosticStatus.Text!="Synthetic result")return false;
                TraceTest("Session status survives provider switching");
                d.SetLanguage("fa");d.sessionStatus.Text="CLI root ended; owned descendants remain active.";if(d.sourceText[d.sessionStatus]!="CLI root ended; owned descendants remain active."||d.codexState.Session!="CLI root ended; owned descendants remain active."||d.sessionStatus.Text!=d.L("CLI root ended; owned descendants remain active."))return false;d.ShowPage("Home");if(!d.homeSession.Visible||d.homeSession.Text!=d.L("CLI root ended; owned descendants remain active."))return false;d.SetLanguage("en");if(d.sessionStatus.Text!="CLI root ended; owned descendants remain active."||d.homeSession.Text!="CLI root ended; owned descendants remain active.")return false;
                d.chooseClaude.PerformClick();TraceTest("Session status after selecting Claude");if(d.homeSession.Visible)return false;d.chooseCodex.PerformClick();TraceTest("Session status after returning to Codex: visible="+d.homeSession.Visible+"; home="+d.homeSession.Text+"; state="+d.codexState.Session+"; current="+d.CurrentCheck.Session+"; source="+d.sourceText[d.sessionStatus]+"; language="+d.uiLanguage);if(!d.homeSession.Visible||d.homeSession.Text!="CLI root ended; owned descendants remain active.")return false;d.ShowPage("Connection");
                TraceTest("Pre-readiness launch gate: launch="+d.launch.Enabled+"; checks="+check+"; launches="+checkAndLaunch+"; codexFresh="+d.codexState.Guard.IsFresh()+"; auth="+d.codexState.Auth+"; doctor="+d.codexState.Doctor+"; route="+(d.codexState.Route!=null));if(checkAndLaunch!=0||check!=2||d.launch.Enabled)return false;
                TraceTest("Synthetic readiness guard generation");
                long generation=d.guard.Begin();
                if(!d.guard.TryComplete(generation))return false;
                d.verifiedRoute=new RouteProfile(null);d.verifiedExe="synthetic";d.verifiedAuth=false;d.verifiedDoctor=false;
                TraceTest("Codex warning readiness presentation");
                d.RenderUpdate();
                if(((WorkspaceButton)d.daily).StatusTone!="warning")return false;
                d.verifiedAuth=true;d.verifiedDoctor=true;d.RenderUpdate();
                TraceTest("Codex success readiness presentation: tone="+((WorkspaceButton)d.daily).StatusTone+"; daily="+d.daily.Text+"; state="+d.codexStateText.Text+"; launch="+d.launch.Enabled);
                if(((WorkspaceButton)d.daily).StatusTone!="success"||d.daily.Text!="Network connected"||d.codexStateText.Text!="Network checks passed")return false;
                if(!d.launch.Enabled)return false;
                TraceTest("Codex launch callback");
                d.launch.PerformClick();if(open!=1)return false;
                TraceTest("Codex home launch action");
                d.ShowPage("Home");d.codexOpen.PerformClick();if(open!=2||d.claudeOpen.Enabled)return false;
                TraceTest("Claude check and cross-provider state isolation");
                d.chooseClaude.PerformClick();d.claudeCheck.PerformClick();if(check!=3||open!=2||!d.codexOpen.Enabled||d.claudeOpen.Enabled||d.codexOpen.Visible)return false;
                TraceTest("Claude launch guard");
                d.claudeOpen.PerformClick();TraceTest("Claude launch guard result: open="+open+"; checkAndLaunch="+checkAndLaunch+"; enabled="+d.claudeOpen.Enabled);if(checkAndLaunch!=0||open!=2)return false;
                TraceTest("Cancel check preserves independent Codex authorization");
                using(var pending=new CancellationTokenSource()){d.active=pending;d.CancelCurrentCheck();TraceTest("Cancel check result: cancelled="+pending.IsCancellationRequested+"; codexFresh="+d.codexState.Guard.IsFresh());if(!pending.IsCancellationRequested||!d.codexState.Guard.IsFresh())return false;d.active=null;d.RenderUpdate();}
                d.ShowPage("Connection");
                TraceTest("Synthetic launch failure handling");
                d.RecordLaunchFailure("CLI could not be started. Verify again.","synthetic Win32 error 5");
                TraceTest("Launch failure state: codexFresh="+d.codexState.Guard.IsFresh()+"; claudeStage="+d.claudeState.Stage+"; logEntry="+d.log.Text.Contains("[claude] CLI launch stopped: synthetic Win32 error 5"));
                if(!d.codexState.Guard.IsFresh()||d.claudeState.Stage!="Check failed"||!d.log.Text.Contains("[claude] CLI launch stopped: synthetic Win32 error 5"))return false;
                TraceTest("Launch failure layout: log="+d.log.Visible+"; mode="+d.mode.Visible+"; folder="+d.folder.Visible+"; desktopCheck="+d.desktopDetailsCheck.Visible+"; desktopOpen="+d.desktopDetailsOpen.Visible+"; scan="+d.scan.Text+"; desktopHeading="+d.desktopActionHeading.Visible+"; cliHeading="+d.cliActionHeading.Text+"; managedPreview="+d.managedCliPreview);
                if(!d.log.Visible||d.mode.Visible||d.folder.Visible||d.desktopDetailsCheck.Visible||d.desktopDetailsOpen.Visible||d.scan.Text!="Connection failed"||d.desktopActionHeading.Visible||d.cliActionHeading.Text!="Claude Code CLI")return false;
                d.BeginActivity("claude",true,"Checking repair eligibility");d.Stage(2,"2 / 6   Verify client startup");d.SetActivityStep("Validating recovered client");
                if(!d.activityOwner.Visible||!d.activityStep.Visible||!d.activityProgress.Visible||d.activityProgress.Value!=2||d.activityOwner.Text!="Claude Code"||d.activityStep.Text!="Validating recovered client"||!d.log.Text.Contains("[claude] Validating recovered client"))return false;
                var translationProbe=new Label{Text="Not checked",Visible=false};d.Controls.Add(translationProbe);d.RegisterText(translationProbe);d.SetLanguage("fa");d.SetToolState(translationProbe,"warning","Connection not verified");if(translationProbe.Text!=d.L("Connection not verified"))return false;d.SetLanguage("en");if(translationProbe.Text!="Connection not verified")return false;d.SetLanguage("fa");d.SetActivityStep("4 / 6   Check selected network route");if(!d.homeActivity.Text.Contains("بررسی مسیر شبکه")||d.homeActivity.Text.Contains("Check selected network route"))return false;d.SetActivityStep("Downloading official Claude Code package.");if(d.homeActivityOwner.Visible||d.homeActivityElapsed.RightToLeft!=RightToLeft.No||d.homeActivity.Text.IndexOf("Claude Code",StringComparison.Ordinal)<0)return false;d.SetLanguage("en");
                d.activityLastHeartbeat=-10000;d.RenderActivityClock();if(!d.log.Text.Contains("[claude] Operation still running"))return false;
                d.EndActivity("Cancelled");if(d.activityRunning||d.activityClock.IsRunning||d.activityStep.Text!="Cancelled"||!d.log.Text.Contains("[claude] Cancelled"))return false;
                d.BeginActivity("desktop",false,"Checking official Desktop registration");if(!d.activityProgress.Visible||!d.activityProgress.Indeterminate||d.activityOwner.Text!="Codex Desktop")return false;d.SetActivityProgress(2,5,false);if(d.activityProgress.Indeterminate||d.activityProgress.Value!=2||d.progress.Maximum!=5)return false;d.EndActivity("Desktop found; connection not verified.");
                d.Stage(0,"Client discovery failed");d.RenderUpdate();if(!d.installClaudeDetails.Visible||!d.installClaudeDetails.Enabled)return false;
                using(var installing=new CancellationTokenSource())
                {
                    d.active=installing;d.installingClaude=true;d.BeginActivity("claude",false,"Installing official Claude Code");d.ShowPage("Home");
                    if(!d.chooseCodex.Enabled||!d.chooseClaude.Enabled||!d.cancelGlobal.Visible||!d.cancelGlobal.Enabled||!d.progress.Visible||!d.progress.Indeterminate||!d.homeActivity.Visible||d.cancel.Visible||d.cancelDetails.Visible)return false;
                    d.chooseCodex.PerformClick();if(d.tool.SelectedIndex!=0||d.codexOpen.Enabled||d.claudeCheck.StatusTone!="busy"||d.claudeCheck.Text!="Installing…"||d.daily.Text=="Connecting…")return false;
                    string saved=d.codexState.Status;
                    d.cancelGlobal.PerformClick();if(!installing.IsCancellationRequested||d.cancelGlobal.Enabled||d.codexState.Status!=saved||d.claudeCheck.Text!="Cancelling…")return false;
                    d.SetClaudeInstallOutcome("Synthetic installer cancelled",false,true);
                    d.EndActivity("Synthetic installer cancelled");d.installingClaude=false;d.active=null;d.RenderUpdate();
                    if(d.cancelGlobal.Visible||d.progress.Visible||d.homeActivity.Visible||!d.chooseClaude.Enabled||d.codexState.Status!=saved||!d.codexOpen.Enabled)return false;
                    d.chooseClaude.PerformClick();if(!d.installClaude.Visible||!d.installClaude.Enabled||d.claudeState.Status!="Synthetic installer cancelled"||d.claudeCheck.Text!="Cancelled"||d.claudeCheck.StatusTone!="neutral")return false;
                    d.SetClaudeInstallOutcome(WinGetProxyOptionBlocked,false);d.RenderUpdate();
                    if(d.claudeCheck.Text!="Installation blocked"||d.claudeCheck.StatusTone!="warning"||d.installClaude.Visible||d.installClaude.Enabled||
                       !d.missingClientSetup.Visible||d.claudeOpen.Enabled)return false;
                    d.ShowPage("Connection");d.RenderUpdate();
                    if(d.installClaudeDetails.Visible||d.installClaudeDetails.Enabled||!d.claudeSetupDetails.Visible)return false;
                    d.ShowPage("Home");d.RenderUpdate();
                    d.SetClaudeInstallOutcome("Synthetic installer failed",false);d.RenderUpdate();if(d.claudeCheck.Text!="Installation failed"||d.claudeCheck.StatusTone!="error"||!d.installClaude.Enabled)return false;
                }
                d.chooseCodex.PerformClick();
                var broker=new TaskCompletionSource<uint>();d.desktopActivationPending=broker.Task;d.RenderUpdate();
                if(d.desktopHome.Enabled||d.desktopCheck.Enabled||!d.codexOpen.Enabled)return false;
                broker.SetResult(1);d.RenderUpdate();if(d.desktopHome.Enabled||!d.desktopCheck.Enabled)return false;
                TraceTest("Independent Desktop readiness and launch observation");
                long dg=d.desktopGuard.Begin();if(!d.desktopGuard.TryComplete(dg))return false;
                d.desktopRegistration="OpenAI.Codex_2p2nqsd0c76g0!App";
                var desktopRoute=new RouteProfile(null);d.RecordDesktopNetworkSuccess(desktopRoute);d.RenderUpdate();
                if(!d.desktopHome.Enabled||d.desktopCheck.StatusTone!="success"||d.desktopStateText.Text!="Network checks passed"||d.desktopRefreshDue<=d.desktopRefreshClock.ElapsedMilliseconds)return false;
                d.desktopHome.PerformClick();if(graphical!=1)return false;
                foreach(string observed in new[]{"running; session not verified","not running","unknown"})
                {
                    d.RecordDesktopLaunchObservation(42,observed);d.RenderUpdate();
                    if(!d.desktopHome.Enabled||d.desktopCheck.StatusTone!="success"||d.desktopVerifiedRoute!=desktopRoute||!d.desktopGuard.IsFresh()||d.desktopStateText.Text!="Network checks passed")return false;
                }
                d.ShowPage("Connection");if(!d.desktopLaunchState.Visible||String.IsNullOrEmpty(d.desktopLaunchState.Text))return false;
                d.ShowPage("Home");d.SetLanguage("fa");if(d.desktopStateText.Text!="آزمون شبکه موفق بود"||d.desktopCheck.StatusTone!="success")return false;d.SetLanguage("en");
                using(var refreshing=new CancellationTokenSource())
                {
                    d.desktopRefresh=refreshing;d.RenderUpdate();
                    if(!d.desktopHome.Enabled||!d.codexOpen.Enabled)return false;
                    d.StopDesktopRefresh();if(!refreshing.IsCancellationRequested)return false;
                    d.desktopGuard.Invalidate();d.MaintainDesktopReadiness();
                    if(d.desktopHome.Enabled||d.desktopCheck.StatusTone=="success"||!d.codexOpen.Enabled)return false;
                    d.desktopRefresh=null;
                }
                d.MaintainDesktopReadiness();if(d.desktopVerifiedRoute!=null||d.desktopHome.Enabled)return false;
                dg=d.desktopGuard.Begin();if(!d.desktopGuard.TryComplete(dg))return false;
                d.RecordDesktopNetworkSuccess(desktopRoute);d.RenderUpdate();
                if(!d.desktopHome.Enabled||!d.codexOpen.Enabled)return false;
                d.LoseDesktopReadiness("Desktop found; connection not verified.","warning");d.RenderUpdate();
                if(d.desktopHome.Enabled||d.desktopCheck.StatusTone!="warning"||!d.codexOpen.Enabled)return false;
                TraceTest("CLI renewal preserves launch and independent Desktop state");
                dg=d.desktopGuard.Begin();if(!d.desktopGuard.TryComplete(dg))return false;
                d.RecordDesktopNetworkSuccess(desktopRoute);d.RenderUpdate();
                long cg;if(!d.codexState.Guard.TryCaptureFresh(out cg))return false;
                var cliRoute=d.codexState.Route;string cliExe=d.codexState.Exe,cliSession=d.codexState.Session;
                d.ScheduleCodexRefresh();
                using(var refreshingCli=new CancellationTokenSource())
                {
                    d.codexRefresh=refreshingCli;d.RenderUpdate();
                    if(!d.codexOpen.Enabled||!d.desktopHome.Enabled||d.codexRefreshDue<=d.codexRefreshClock.ElapsedMilliseconds)return false;
                    if(!d.codexState.Guard.TryRenew(cg))return false;
                    d.RenderUpdate();
                    if(!d.codexOpen.Enabled||d.codexState.Route!=cliRoute||d.codexState.Exe!=cliExe||d.codexState.Session!=cliSession||d.desktopVerifiedRoute!=desktopRoute)return false;
                    d.StopCodexRefresh();if(!refreshingCli.IsCancellationRequested)return false;
                    d.codexRefresh=null;
                }
                if(!d.codexState.Guard.TryCaptureFresh(out cg)||!d.codexState.Guard.TryRevoke(cg))return false;
                d.RenderUpdate();if(d.codexOpen.Enabled||!d.desktopHome.Enabled)return false;
                TraceTest("Prolonged transient failure retains an isolated slow recovery schedule");
                d.codexRecoveryAttempts=RouteSessionGuard.MaxAutomaticRecoveryAttempts;
                long codexBefore=d.codexRefreshClock.ElapsedMilliseconds;
                d.ScheduleCodexRecovery("Synthetic transport timeout");
                d.RenderUpdate();
                if(!d.codexRecoveryPending||d.codexRefreshDue<codexBefore+RouteSessionGuard.PersistentObservationIntervalMilliseconds||
                    d.codexOpen.Enabled||!d.desktopHome.Enabled||d.codexState.Route!=cliRoute||d.codexState.Session!=cliSession)return false;
                d.StopCodexRefresh();
                if(d.codexRecoveryPending||d.codexRefreshDue!=Int64.MaxValue)return false;
                d.desktopGuard.Invalidate();
                d.desktopRecoveryAttempts=RouteSessionGuard.MaxAutomaticRecoveryAttempts;
                long desktopBefore=d.desktopRefreshClock.ElapsedMilliseconds;
                d.ScheduleDesktopRecovery("Synthetic transport timeout");
                d.RenderUpdate();
                if(!d.desktopRecoveryPending||d.desktopRefreshDue<desktopBefore+RouteSessionGuard.PersistentObservationIntervalMilliseconds||
                    d.desktopHome.Enabled||d.desktopVerifiedRoute!=desktopRoute)return false;
                long recovered=d.desktopGuard.Begin();
                if(!d.desktopGuard.TryComplete(recovered))return false;
                d.RecordDesktopNetworkSuccess(desktopRoute);
                d.RenderUpdate();
                if(d.desktopRecoveryPending||d.desktopRecoveryAttempts!=0||!d.desktopHome.Enabled||d.codexOpen.Enabled)return false;
                d.LoseDesktopReadiness("Desktop found; connection not verified.","warning");
                d.desktopActivationPending=null;d.chooseClaude.PerformClick();d.ShowPage("Connection");
                d.ShowPage("Home");if(!d.installClaude.Visible)return false;d.mode.SelectedItem="Manual";d.RenderUpdate();if(d.installClaude.Enabled)return false;d.mode.SelectedItem="System";
                d.ShowPage("Settings");d.ShowSettingsSection("Privacy and diagnostics");
                if(!d.autoRepair.Visible||!d.autoRepairClaude.Visible||d.autoRepair.Checked||d.autoRepairClaude.Checked)return false;
                d.ShowSettingsSection("Software updates");
                if(!d.checkUpdate.Visible||!d.checkUpdate.Enabled)return false;
                d.Invalidate("Synthetic invalidation");if(d.launch.Enabled)return false;
                TraceTest("Diagnostic log scroll and selection fixture");
                d.ShowPage("Connection");d.log.Text=String.Join(Environment.NewLine,System.Linq.Enumerable.Repeat("Synthetic scroll fixture",100));
                d.PerformLayout();Application.DoEvents();d.SyncLogRail();
                if(d.log.ScrollBars!=RichTextBoxScrollBars.None||d.log.ScrollRange<=0||!d.logRail.Enabled)return false;
                d.log.Select(0,9);d.log.SetScrollOffset(0);d.Write("Synthetic append while reading");
                if(d.log.SelectionStart!=0||d.log.SelectionLength!=9||d.log.ScrollOffset>2*d.log.Font.Height)return false;
                d.log.Select(d.log.TextLength,0);d.log.SetScrollOffset(d.log.ScrollRange);Application.DoEvents();
                if(d.log.ScrollOffset<=0)return false;
                TraceTest("Close shown window");
                d.Close();TraceTest("Shown-window test complete");return true;
            }
        }
        // Network readiness and broker/process observations are independent.
        // Independent CLI monitor. Never starts an interactive client or sends a model prompt.
        private void ScheduleCodexRefresh(){codexRecoveryPending=false;codexRecoveryAttempts=0;codexRefreshDue=codexRefreshClock.ElapsedMilliseconds+RouteSessionGuard.CodexRefreshIntervalMilliseconds;}
        private void StopCodexRefresh()
        {
            codexRecoveryPending=false;codexRecoveryAttempts=0;codexRefreshDue=Int64.MaxValue;
            if(codexRefresh!=null&&!codexRefresh.IsCancellationRequested)codexRefresh.Cancel();
        }
        private void ScheduleCodexRecovery(string failure)
        {
            if(RouteSessionGuard.IsSparseRecovery(codexRecoveryAttempts))
            {
                codexRecoveryPending=true;codexRefreshDue=codexRefreshClock.ElapsedMilliseconds+RouteSessionGuard.PersistentObservationIntervalMilliseconds;
                codexState.Stage="Connection not verified";
                codexState.Status="Connection not verified";
                Write("[codex] Rapid recovery exhausted. Monitoring continues every two minutes; launch remains locked. Existing CLI process remains untouched.");
                return;
            }
            int attempt=++codexRecoveryAttempts;
            codexRecoveryPending=true;
            codexRefreshDue=codexRefreshClock.ElapsedMilliseconds+RouteSessionGuard.RecoveryDelayMilliseconds(attempt);
            codexState.Stage="Connection not verified";
            codexState.Status="Connection not verified";
            Write("[codex] Readiness unconfirmed; same-route recheck "+attempt+"/"+RouteSessionGuard.MaxAutomaticRecoveryAttempts+" scheduled. Existing CLI process remains untouched.");
        }
        private bool CanRecoverExpiredCodex()
        {
            return managedCliPreview&&!closing&&codexRefreshDue!=Int64.MaxValue&&codexState.Route!=null&&codexState.Auth&&codexState.Doctor&&!codexState.WebsiteWarning&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0&&codexState.Guard.HasNaturallyExpiredAuthorization();
        }
        private void MaintainCodexReadiness()
        {
            if(offlineMode||closing||codexRefresh!=null||updating||launchPending||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||(activityRunning&&activityClient=="codex"))return;
            if(codexState.Route==null||!codexState.Auth||(!codexState.Doctor&&!codexRecoveryPending)||codexState.WebsiteWarning||(!codexRecoveryPending&&!codexState.Guard.IsFresh()&&!CanRecoverExpiredCodex()))return;
            if(codexRefreshClock.ElapsedMilliseconds>=codexRefreshDue)RefreshCodexReadiness();
        }
        private async void RefreshCodexReadiness()
        {
            long lease,startedAt;
            if(closing||codexRefresh!=null||codexState.Route==null)return;
            bool recovery=codexRecoveryPending;
            if(recovery)
            {
                if(!managedCliPreview||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                lease=codexState.Guard.Begin();startedAt=0;codexRecoveryPending=false;
            }
            else if(!codexState.Guard.TryCaptureRefresh(out lease,out startedAt))
            {
                if(!CanRecoverExpiredCodex()||!codexState.Guard.TryBeginExpiredRecovery(out lease))return;
                recovery=true;startedAt=0;
            }
            long recoveryStarted=codexRefreshClock.ElapsedMilliseconds;
            RouteProfile prior=codexState.Route;
            string exe=codexState.Exe,project=codexState.Folder,path=codexState.SearchPath,chosenMode=mode.Text,chosenProxy=proxy.Text;
            var own=new CancellationTokenSource();codexRefresh=own;
            bool renewed=false,transient=false;string failure="Check failed — see diagnostics";
            try
            {
                Write("[codex] Automatic network recheck started; no model request or console launch.");
                var endpoints=new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")};
                RouteProfile profile;
                try{profile=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,endpoints);},own.Token);}
                catch(InvalidOperationException){failure="Waiting for the last verified route.";transient=managedCliPreview;return;}
                own.Token.ThrowIfCancellationRequested();
                if(!prior.SameRoute(profile)&&(!recovery||!prior.CanRevalidateResolvedRoute(chosenMode,profile))){failure="Waiting for the selected route.";transient=managedCliPreview;return;}
                if(!await Task.Run(delegate{return profile.CheckLocalListener(1500,own.Token);},own.Token)){failure="Configured local proxy is unavailable.";transient=true;return;}
                // Retain the exact already verified executable and child PATH, including isolated recovery.
                // Do not rediscover a different installation during a background check.
                bool sameClient=await Task.Run(delegate{return Directory.Exists(project)&&File.Exists(exe);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!sameClient)return;
                ProcessStartInfo authInfo=CliPathGuard.Create(exe,"login status",false,Environment.SystemDirectory,path);profile.Apply(authInfo);
                ProbeResult auth=await Task.Run(delegate{return DiagnosticRunner.Run(authInfo,10000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(auth.TimedOut||!auth.OutputComplete||auth.ExitCode!=0){failure="Local sign-in not confirmed";return;}
                if(!codexState.Doctor)
                {
                    // Before the first successful Doctor result, rerun the public preflight.
                    // This prevents repeatedly invoking Doctor through an unresolved outage.
                    HttpsProbe bad=await ProbeRouteUntilFailure(profile,endpoints,own.Token);
                    if(bad!=null){transient=bad.MayObserveSameRoute;return;}
                }
                ProcessStartInfo doctorInfo=CliPathGuard.Create(exe,"doctor --network-only --json",false,Environment.SystemDirectory,path);profile.Apply(doctorInfo);
                ProbeResult doctor=await Task.Run(delegate{return DiagnosticRunner.Run(doctorInfo,45000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                bool confirmed;Write("[codex] Automatic Doctor: "+ProviderDiagnostics.CodexJsonSummary(doctor,out confirmed));
                if(!confirmed&&!RouteSessionGuard.IsSparseRecovery(codexRecoveryAttempts)&&ProviderDiagnostics.CodexSameRouteRetryEligible(doctor)&&(recovery||codexState.Guard.IsFresh()))
                {
                    transient=true;
                    if(!recovery)
                    {
                        long nextGeneration;
                        if(!codexState.Guard.TryBeginRefreshRecovery(lease,startedAt,out nextGeneration))
                        {failure="Connection verification expired during recovery preparation.";return;}
                        lease=nextGeneration;recovery=true;recoveryStarted=codexRefreshClock.ElapsedMilliseconds;
                    }
                    Write("[codex] Temporary HTTP/WebSocket warning; launch authorization revoked. One bounded recheck on unchanged route.");
                    await Task.Delay(1500,own.Token);
                    RouteProfile retryRoute=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,endpoints);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(!profile.SameRoute(retryRoute)){transient=true;failure="Configured route changed during the check.";return;}
                    ProcessStartInfo retry=CliPathGuard.Create(exe,"doctor --network-only --json",false,Environment.SystemDirectory,path);profile.Apply(retry);
                    doctor=await Task.Run(delegate{return DiagnosticRunner.Run(retry,20000,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    Write("[codex] Automatic Doctor recheck: "+ProviderDiagnostics.CodexJsonSummary(doctor,out confirmed));
                    transient=!confirmed&&ProviderDiagnostics.CodexSameRouteRetryEligible(doctor);
                }
                if(!confirmed)
                {
                    bool split=ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(doctor);
                    transient=ProviderDiagnostics.CodexSameRouteRetryEligible(doctor)||split;
                    Write("[codex] "+ProviderDiagnostics.CodexFailureEvidence(doctor));
                    Write("[codex] Background split decision: "+ProviderDiagnostics.CodexBackgroundSplitDecision(doctor)+".");
                    if(split)Write("[codex] Readiness unconfirmed, not a session disconnect. Delayed same-route observation only.");
                    return;
                }
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!profile.SameRoute(current)){transient=true;failure="Configured route changed during the check.";return;}
                if(closing||codexState.Route!=prior||codexState.Exe!=exe||mode.Text!=chosenMode||proxy.Text!=chosenProxy||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                if(recovery)
                {
                    if(codexRefreshClock.ElapsedMilliseconds-recoveryStarted>=120000||!codexState.Guard.TryComplete(lease))return;
                    codexState.Stage="6 / 6   Checks finished - review status";
                    codexState.Status="Network diagnostics passed; launch readiness renewed. Live model session not tested.";
                }
                else if(!codexState.Guard.TryCompleteRefresh(lease,startedAt))return;
                codexState.Route=profile;codexState.Doctor=true;
                ScheduleCodexRefresh();renewed=true;Write("[codex] Automatic network recheck passed; launch readiness renewed. Live model session not tested.");
            }
            catch(OperationCanceledException){}
            catch(Exception){if(!closing&&!own.IsCancellationRequested)Write("[codex] Automatic network recheck failed.");}
            finally
            {
                if(!closing&&!own.IsCancellationRequested&&!renewed&&codexState.Route==prior&&codexState.Guard.TryRevoke(lease))
                {
                    if(managedCliPreview&&transient)ScheduleCodexRecovery(failure);
                    else
                    {
                        codexRecoveryPending=false;codexRecoveryAttempts=0;
                        codexState.Reset();codexState.Stage="Check failed";codexState.Status="Connection not verified";codexRefreshDue=Int64.MaxValue;
                        Write("[codex] Automatic recheck not confirmed; launch locked until explicit recheck. Existing CLI process was not terminated.");
                    }
                }
                codexRefresh=null;own.Dispose();if(!closing)RenderUpdate();
            }
        }
        private void ScheduleClaudeRefresh()
        {
            claudeRecoveryPending=false;claudeRecoveryAttempts=0;
            claudeRefreshDue=claudeRefreshClock.ElapsedMilliseconds+30000;
        }
        private void StopClaudeRefresh()
        {
            claudeRecoveryPending=false;claudeRecoveryAttempts=0;claudeRefreshDue=Int64.MaxValue;
            if(claudeRefresh!=null&&!claudeRefresh.IsCancellationRequested)claudeRefresh.Cancel();
        }
        private void ScheduleClaudeRecovery(string failure)
        {
            if(RouteSessionGuard.IsSparseRecovery(claudeRecoveryAttempts))
            {
                claudeRecoveryPending=true;claudeRefreshDue=claudeRefreshClock.ElapsedMilliseconds+RouteSessionGuard.PersistentObservationIntervalMilliseconds;
                claudeState.Stage="Connection not verified";
                claudeState.Status="Connection not verified";
                Write("[claude] Rapid recovery exhausted. Monitoring continues every two minutes; launch remains locked. Existing CLI process remains untouched.");
                return;
            }
            int attempt=++claudeRecoveryAttempts;
            claudeRecoveryPending=true;
            claudeRefreshDue=claudeRefreshClock.ElapsedMilliseconds+RouteSessionGuard.RecoveryDelayMilliseconds(attempt);
            claudeState.Stage="Connection not verified";
            claudeState.Status="Connection not verified";
            Write("[claude] Temporary readiness failure; same-route recheck "+attempt+"/"+RouteSessionGuard.MaxAutomaticRecoveryAttempts+" scheduled. Existing CLI process remains untouched.");
        }
        private bool CanRecoverExpiredClaude()
        {
            return !offlineMode&&!closing&&claudeRefreshDue!=Int64.MaxValue&&claudeState.Route!=null&&claudeState.Exe!=null&&claudeState.Folder!=null&&claudeState.Auth&&!claudeState.WebsiteWarning&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0&&claudeState.Guard.HasNaturallyExpiredAuthorization();
        }
        private void MaintainClaudeReadiness()
        {
            if(offlineMode||closing||claudeRefresh!=null||updating||launchPending||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||(activityRunning&&activityClient=="claude"))return;
            if(claudeState.WebsiteWarning||!claudeState.Auth||claudeState.Route==null||claudeState.Exe==null||claudeState.Folder==null||(!claudeRecoveryPending&&!claudeState.Guard.IsFresh()&&!CanRecoverExpiredClaude()))return;
            if(claudeRefreshClock.ElapsedMilliseconds>=claudeRefreshDue)RefreshClaudeReadiness();
        }
        private async void RefreshClaudeReadiness()
        {
            if(offlineMode||closing||claudeRefresh!=null||claudeState.Route==null||!claudeState.Auth||claudeState.WebsiteWarning||updating||launchPending||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||(activityRunning&&activityClient=="claude"))return;
            long lease=0,startedAt=0,recoveryGeneration=0;
            bool recovery=claudeRecoveryPending;
            if(recovery)
            {
                if(Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                recoveryGeneration=claudeState.Guard.Begin();lease=recoveryGeneration;claudeRecoveryPending=false;
            }
            else
            {
                if(!claudeState.Guard.TryCaptureScheduledRefresh(CanRecoverExpiredClaude(),out lease,out startedAt,out recovery))return;
                if(recovery)
                {
                    recoveryGeneration=lease;claudeState.Stage="Connection not verified";claudeState.Status="Connection not verified";
                    Write("[claude] Readiness lease expired while waiting; full same-route verification required. Existing CLI process remains untouched.");
                }
            }
            RouteProfile prior=claudeState.Route;
            string exe=claudeState.Exe,project=claudeState.Folder,path=claudeState.SearchPath,chosenMode=mode.Text,chosenProxy=proxy.Text;
            var endpoints=new[]{new Uri("https://api.anthropic.com/"),new Uri("https://claude.ai/")};
            var own=new CancellationTokenSource();claudeRefresh=own;
            bool renewed=false,transient=false,websiteWarning=false,apiReachable=false;string failure="Claude network checks were not confirmed.";
            try
            {
                Write("[claude] Automatic network recheck started; no model request, login change or console launch.");
                RouteProfile profile;
                try{profile=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,endpoints);},own.Token);}
                catch(InvalidOperationException){failure="Waiting for the last verified route.";transient=true;return;}
                own.Token.ThrowIfCancellationRequested();
                if(!prior.SameRoute(profile)&&(!recovery||!prior.CanRevalidateResolvedRoute(chosenMode,profile))){failure="Waiting for the selected route.";transient=true;return;}
                if(!await Task.Run(delegate{return profile.CheckLocalListener(1500,own.Token);},own.Token))
                {failure="Configured local proxy is unavailable.";transient=true;return;}
                bool sameClient=await Task.Run(delegate{return Directory.Exists(project)&&File.Exists(exe);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!sameClient){failure="Previously verified client or project is unavailable.";return;}
                ProcessStartInfo authInfo=CliPathGuard.Create(exe,"auth status",false,Environment.SystemDirectory,path);profile.Apply(authInfo);ProviderDiagnostics.UseOfficialClaudeAccount(authInfo);
                ProbeResult auth=await Task.Run(delegate{return DiagnosticRunner.Run(authInfo,15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                ClaudeAuthState authState=ProviderDiagnostics.ClaudeAuth(auth,true);
                if(authState!=ClaudeAuthState.Configured){failure="Local sign-in not confirmed";return;}
                for(int i=0;i<endpoints.Length;i++)
                {
                    HttpsProbe probe=await Task.Run(delegate{return profile.Probe(endpoints[i],own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    Write("[claude] "+endpoints[i].Host+": "+probe.Detail+"; origin status="+probe.Status+"; proxy CONNECT="+probe.ConnectStatus);
                    if(!probe.Reachable&&probe.TransientTransportFailure&&!RouteSessionGuard.IsSparseRecovery(claudeRecoveryAttempts))
                    {
                        transient=true;
                        if(!recovery)
                        {
                            long nextGeneration;
                            if(!claudeState.Guard.TryBeginRefreshRecovery(lease,startedAt,out nextGeneration))
                            {failure="Connection verification expired during recovery preparation.";return;}
                            recoveryGeneration=nextGeneration;lease=nextGeneration;recovery=true;
                        }
                        Write("[claude] Temporary transport interruption; launch authorization revoked. One bounded recheck on unchanged route.");
                        await Task.Delay(1500,own.Token);
                        RouteProfile retryRoute=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,endpoints);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        if(!profile.SameRoute(retryRoute)){transient=true;failure="Configured route changed during the check.";return;}
                        probe=await Task.Run(delegate{return profile.Probe(endpoints[i],own.Token);},own.Token);
                        own.Token.ThrowIfCancellationRequested();
                        Write("[claude] "+endpoints[i].Host+" recheck: "+probe.Detail+"; origin status="+probe.Status+"; proxy CONNECT="+probe.ConnectStatus);
                    }
                    // Classify the final result, not the initial failed probe.
                    // A successful retry must not carry a stale transient flag.
                    transient=!probe.Reachable&&probe.TransientTransportFailure;
                    if(endpoints[i].Host=="api.anthropic.com")apiReachable=probe.Reachable;
                    if(!probe.Reachable)
                    {
                        if(apiReachable&&IsAdvisoryClaudeWebsiteFailure(apiReachable,endpoints[i],probe))
                        {
                            websiteWarning=true;
                            Write("[claude] claude.ai origin HTTP 403; api.anthropic.com remains reachable. CLI launch withheld; no model access inferred.");
                            continue;
                        }
                        transient=probe.MayObserveSameRoute;
                        failure=probe.ExitCode==28?"Network request timed out. Review diagnostic details.":"Claude network check failed; account status and model access remain unverified.";
                        return;
                    }
                }
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!profile.SameRoute(current)){transient=true;failure="Configured route changed during the check.";return;}
                if(closing||claudeState.Route!=prior||claudeState.Exe!=exe||claudeState.Folder!=project||claudeState.SearchPath!=path||mode.Text!=chosenMode||proxy.Text!=chosenProxy||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                bool completed=recovery?claudeState.Guard.TryComplete(recoveryGeneration):claudeState.Guard.TryCompleteRefresh(lease,startedAt);
                if(!completed)return;
                claudeState.Route=profile;claudeState.Auth=authState==ClaudeAuthState.Configured;
                claudeState.WebsiteWarning=websiteWarning;
                claudeState.Stage=websiteWarning?"Connection unconfirmed":"Network checks passed";
                claudeState.Status=websiteWarning?ClaudeCliAccessWarning:authState==ClaudeAuthState.Configured?"HTTPS and local sign-in verified; model not tested.":"Local sign-in not confirmed";
                if(!websiteWarning&&claudeState.Auth)ScheduleClaudeRefresh();
                else {claudeRecoveryPending=false;claudeRecoveryAttempts=0;claudeRefreshDue=Int64.MaxValue;}
                renewed=true;
                Write(websiteWarning?"[claude] Anthropic API host responded; claude.ai returned HTTP 403. CLI launch remains disabled; account and model access remain unverified.":"[claude] Automatic network recheck passed; existing CLI session was not restarted.");
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(!own.IsCancellationRequested&&!closing){failure="Claude network recheck failed; see diagnostics.";Write("[claude] Automatic network recheck failed: "+ex.GetType().Name);}}
            finally
            {
                if(!closing&&!own.IsCancellationRequested&&!renewed&&claudeState.Route==prior&&claudeState.Guard.TryRevoke(lease))
                {
                    if(transient)ScheduleClaudeRecovery(failure);
                    else
                    {
                        claudeRecoveryPending=false;claudeRecoveryAttempts=0;claudeState.Reset();
                        claudeState.Stage="Check failed";claudeState.Status="Connection not verified";
                        claudeRefreshDue=Int64.MaxValue;
                        Write("[claude] Automatic recheck not confirmed; run Check environment before another launch. Existing CLI process was not terminated.");
                    }
                }
                claudeRefresh=null;own.Dispose();if(!closing)RenderUpdate();
            }
        }
        private static Task<HttpsProbe> ProbeRouteUntilFailure(RouteProfile route,Uri[] endpoints,CancellationToken token)
        {
            return Task.Run(delegate
            {
                foreach(Uri endpoint in endpoints)
                {
                    token.ThrowIfCancellationRequested();
                    HttpsProbe probe=route.Probe(endpoint,token);
                    if(!probe.Reachable)return probe;
                }
                return (HttpsProbe)null;
            },token);
        }
        private bool WatchInitialCodexDesktopTransport(RouteProfile profile,string health,long generation,CancellationToken token)
        {
            if(!managedCliPreview||closing||codexDesktopMonitoringStopped||token.IsCancellationRequested||health!="ok"||
                !DesktopActivation.IsSupportedId(desktopRegistration)||profile==null||
                Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0||!desktopGuard.TryRevoke(generation))return false;
            desktopVerifiedRoute=profile;
            ScheduleDesktopRecovery("Initial transport unavailable.");
            WriteActivity("Initial transport unavailable; same-route recovery scheduled. No app opened.");
            return true;
        }
        private void RecordDesktopNetworkSuccess(RouteProfile route)
        {
            desktopVerifiedRoute=route;desktopTone="success";desktopEvidence="Network checks passed";
            desktopRecoveryPending=false;desktopRecoveryAttempts=0;
            desktopRefreshDue=desktopRefreshClock.ElapsedMilliseconds+RouteSessionGuard.DesktopRefreshIntervalMilliseconds;
        }
        private void RecordDesktopLaunchObservation(uint processId,string observation)
        {
            desktopLaunchEvidence=observation=="not running"?"Desktop activation process ended; inspect official app or its existing window.":processId==0?"Desktop activation accepted; process not identified.":"Windows accepted Desktop activation. Actual Desktop connection remains unverified.";
        }
        // Broker activation does not establish process ownership. Never kill a Desktop PID.
        private void StopDesktopMonitoring()
        {
            if(closing||!managedCliPreview)return;
            codexDesktopMonitoringStopped=true;
            StopDesktopRefresh();
            if(desktopChecking&&active!=null&&!updating)active.Cancel();
            LoseDesktopReadiness("Desktop monitoring stopped. Close the official app to end its connection.","neutral");
            desktopLaunchEvidence="Desktop monitoring stopped. An already-issued Windows activation may still complete.";
            Write("[desktop] Monitoring stopped by user; no app process terminated and no account changes made.");
            RenderUpdate();
        }
        private void StopDesktopRefresh()
        {
            if(desktopRefresh!=null&&!desktopRefresh.IsCancellationRequested)desktopRefresh.Cancel();
        }
        private void LoseDesktopReadiness(string reason,string tone)
        {
            desktopGuard.Invalidate();desktopVerifiedRoute=null;desktopRecoveryPending=false;desktopRecoveryAttempts=0;desktopRefreshDue=Int64.MaxValue;desktopTone=tone;desktopEvidence=reason;
        }
        private void ScheduleDesktopRecovery(string failure)
        {
            if(RouteSessionGuard.IsSparseRecovery(desktopRecoveryAttempts))
            {
                desktopRecoveryPending=true;desktopRefreshDue=desktopRefreshClock.ElapsedMilliseconds+RouteSessionGuard.PersistentObservationIntervalMilliseconds;desktopTone="warning";
                desktopEvidence="Connection not verified";
                Write("[desktop] Rapid recovery exhausted. Monitoring continues every two minutes; launch remains locked. The official app was not restarted or terminated.");
                return;
            }
            int attempt=++desktopRecoveryAttempts;
            desktopRecoveryPending=true;desktopRefreshDue=desktopRefreshClock.ElapsedMilliseconds+RouteSessionGuard.RecoveryDelayMilliseconds(attempt);
            desktopTone="warning";desktopEvidence="Connection not verified";
            Write("[desktop] Readiness unconfirmed; same-route recheck "+attempt+"/"+RouteSessionGuard.MaxAutomaticRecoveryAttempts+" scheduled. No app restart or termination.");
        }
        private bool CanRecoverExpiredDesktop()
        {
            return managedCliPreview&&!offlineMode&&!closing&&!codexDesktopMonitoringStopped&&desktopRefreshDue!=Int64.MaxValue&&desktopVerifiedRoute!=null&&DesktopActivation.IsSupportedId(desktopRegistration)&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0&&desktopGuard.HasNaturallyExpiredAuthorization();
        }
        private void MaintainDesktopReadiness()
        {
            if(desktopRecoveryPending)
            {
                if(!offlineMode&&Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0&&desktopRefresh==null&&desktopRefreshClock.ElapsedMilliseconds>=desktopRefreshDue&&DesktopCanCheck())RefreshDesktopReadiness();
                return;
            }
            if(desktopVerifiedRoute==null)return;
            if(!desktopGuard.IsFresh())
            {
                if(desktopRefresh==null&&CanRecoverExpiredDesktop())
                {
                    // The queue may have occupied the entire lease. Do not
                    // discard the known route just because the timer ran late.
                    if(desktopTone!="warning"){desktopTone="warning";desktopEvidence="Connection not verified";RenderUpdate();}
                    if(desktopRefreshClock.ElapsedMilliseconds>=desktopRefreshDue&&DesktopCanCheck())RefreshDesktopReadiness();
                }
                else if(desktopRefresh==null&&desktopRecoveryAttempts<RouteSessionGuard.MaxAutomaticRecoveryAttempts)
                {LoseDesktopReadiness("Desktop verification expired. Recheck.","neutral");RenderUpdate();}
                else if(desktopRefresh!=null&&desktopTone=="success")
                {desktopTone="neutral";desktopEvidence="Desktop verification expired. Recheck.";RenderUpdate();}
                return;
            }
            if(!offlineMode&&desktopRefresh==null&&desktopRefreshClock.ElapsedMilliseconds>=desktopRefreshDue&&DesktopCanCheck())
                RefreshDesktopReadiness();
        }
        private async void RefreshDesktopReadiness()
        {
            bool recovering=desktopRecoveryPending;
            if(desktopRefresh!=null||desktopVerifiedRoute==null||!DesktopCanCheck()||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
            long lease=0,startedAt=0,recoveryGeneration=0;
            if(recovering)
            {
                if(Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                recoveryGeneration=desktopGuard.Begin();lease=recoveryGeneration;desktopRecoveryPending=false;
            }
            else
            {
                if(!desktopGuard.TryCaptureScheduledRefresh(CanRecoverExpiredDesktop(),out lease,out startedAt,out recovering))return;
                if(recovering)
                {
                    recoveryGeneration=lease;
                    desktopTone="warning";desktopEvidence="Connection not verified";RenderUpdate();
                    Write("[desktop] Readiness lease expired while waiting; full same-route verification required. Existing app remains untouched.");
                }
            }
            RouteProfile prior=desktopVerifiedRoute;string expectedId=desktopRegistration;
            var own=new CancellationTokenSource();desktopRefresh=own;
            bool renewed=false,transient=false;string failure="Check failed — see diagnostics";
            try
            {
                Write("[desktop] Automatic network recheck started; no app activation or model request.");
                var endpoints=new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")};
                RouteProfile profile;
                try{profile=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);}
                catch(InvalidOperationException){failure="Waiting for the last verified route.";transient=managedCliPreview;return;}
                own.Token.ThrowIfCancellationRequested();
                if(!prior.SameRoute(profile)&&(!recovering||!prior.CanRevalidateResolvedRoute("System",profile))){failure="Waiting for the selected Windows route.";transient=managedCliPreview;return;}
                var result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),10000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!String.Equals(expectedId,DesktopActivation.SelectId(result),StringComparison.OrdinalIgnoreCase)){failure="Desktop verification expired or unavailable.";return;}
                var package=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.HealthCheck(),10000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(DesktopActivation.PackageHealth(package)!="ok"){failure="Desktop package or registration needs attention.";return;}
                if(!await Task.Run(delegate{return profile.CheckLocalListener(1500,own.Token);},own.Token)){failure="Configured local proxy is unavailable.";transient=true;return;}
                if(recovering)
                {
                    HttpsProbe bad=await ProbeRouteUntilFailure(profile,endpoints,own.Token);
                    if(bad!=null){transient=bad.MayObserveSameRoute;return;}
                }
                ProcessStartInfo bundled=DesktopActivation.BundledDoctor();profile.Apply(bundled);
                ProbeResult doctor=await Task.Run(delegate{return DiagnosticRunner.Run(bundled,65000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                Write("[desktop] "+DesktopActivation.BundledDoctorSummary(doctor));
                bool confirmed;ProviderDiagnostics.CodexJsonSummary(doctor,out confirmed);
                if(!confirmed&&managedCliPreview&&!RouteSessionGuard.IsSparseRecovery(desktopRecoveryAttempts)&&ProviderDiagnostics.CodexSameRouteRetryEligible(doctor))
                {
                    transient=true;
                    if(!recovering)
                    {
                        if(!desktopGuard.TryBeginRefreshRecovery(lease,startedAt,out recoveryGeneration))return;
                        recovering=true;
                    }
                    desktopTone="warning";desktopEvidence="Connection unconfirmed";RenderUpdate();
                    Write("[desktop] HTTP/WebSocket warning; launch locked. One bounded recheck on the unchanged Windows route; no app restart.");
                    await Task.Delay(10000,own.Token);
                    var retryRoute=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(!profile.SameRoute(retryRoute)){transient=true;failure="Configured route changed during the check.";return;}
                    transient=false; // Identity and integrity failures must not inherit a transport retry decision.
                    var retryRegistration=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),10000,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(!String.Equals(expectedId,DesktopActivation.SelectId(retryRegistration),StringComparison.OrdinalIgnoreCase)){failure="Desktop verification expired or unavailable.";return;}
                    var retryHealth=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.HealthCheck(),10000,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    if(DesktopActivation.PackageHealth(retryHealth)!="ok"){failure="Desktop package or registration needs attention.";return;}
                    if(!await Task.Run(delegate{return retryRoute.CheckLocalListener(1500,own.Token);},own.Token)){failure="Configured local proxy is unavailable.";transient=true;return;}
                    var retry=DesktopActivation.BundledDoctor();retryRoute.Apply(retry);
                    doctor=await Task.Run(delegate{return DiagnosticRunner.Run(retry,45000,own.Token);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    Write("[desktop] Recovery: "+DesktopActivation.BundledDoctorSummary(doctor));
                    ProviderDiagnostics.CodexJsonSummary(doctor,out confirmed);
                    transient=!confirmed&&ProviderDiagnostics.CodexSameRouteRetryEligible(doctor);
                }
                if(!confirmed)
                {
                    bool split=ProviderDiagnostics.CodexBackgroundSplitRecheckEligible(doctor);
                    transient=ProviderDiagnostics.CodexSameRouteRetryEligible(doctor)||split;
                    failure="Desktop found; connection not verified.";
                    Write("[desktop] Background split decision: "+ProviderDiagnostics.CodexBackgroundSplitDecision(doctor)+".");
                    if(split)Write("[desktop] Readiness unconfirmed, not a session disconnect. Delayed same-route observation only.");
                    return;
                }
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!profile.SameRoute(current)){transient=true;failure="Configured route changed during the check.";return;}
                if(closing||desktopVerifiedRoute!=prior||desktopRegistration!=expectedId||Interlocked.CompareExchange(ref networkNotificationPending,0,0)!=0)return;
                if(!(recovering?desktopGuard.TryComplete(recoveryGeneration):desktopGuard.TryCompleteRefresh(lease,startedAt)))return;
                RecordDesktopNetworkSuccess(profile);renewed=true;
                Write("[desktop] Automatic network recheck passed; bundled-engine network readiness renewed. Running Desktop session and model response not verified.");
            }
            catch(OperationCanceledException){}
            catch(Exception){if(!own.IsCancellationRequested&&!closing)Write("[desktop] Automatic network recheck failed.");}
            finally
            {
                if(!closing&&!own.IsCancellationRequested&&desktopVerifiedRoute==prior&&!renewed&&desktopGuard.TryRevoke(recovering?recoveryGeneration:lease))
                {
                    if(managedCliPreview&&transient&&!codexDesktopMonitoringStopped)ScheduleDesktopRecovery(failure);
                    else {LoseDesktopReadiness(failure,"warning");Write("[desktop] Automatic recheck not confirmed; launch locked until explicit recheck. The official app was not restarted or terminated.");}
                }
                desktopRefresh=null;own.Dispose();
                if(!closing)RenderUpdate();
            }
        }
        private bool DesktopAvailable()
        {return !closing&&active==null&&!updating&&!launchPending&&(mode.Text=="System"||mode.Text=="Direct");}
        private bool DesktopCanCheck()
        {return DesktopAvailable()&&(desktopActivationPending==null||desktopActivationPending.IsCompleted);}
        private bool DesktopCanOpen()
        {return DesktopCanCheck()&&desktopTone=="success"&&desktopVerifiedRoute!=null&&desktopGuard.IsFresh()&&DesktopActivation.IsSupportedId(desktopRegistration);}
        private bool CanOpenCli(ClientCheck state)
        {
            // Launch requires a fresh, positive result; provider model access is a separate test.
            return !closing&&active==null&&!updating&&!launchPending&&ValidRouteInput(mode.Text,proxy.Text)&&!state.DisconnectPending&&state.Route!=null&&state.Exe!=null&&(state==codexState||state==claudeState)&&ToneFor(state,state==codexState,false,true)=="success"&&(state!=claudeState||Interlocked.CompareExchange(ref networkNotificationPending,0,0)==0);
        }
        private void OpenDesktopRepair()
        {
            if(closing||active!=null||updating||launchPending||tool.SelectedIndex!=0||!desktopRepairSuggested)return;
            try{Process.Start(new ProcessStartInfo("ms-settings:appsfeatures"){UseShellExecute=true});Write("[desktop] Windows installed apps opened. Select Codex > Advanced options > Repair, if offered. Do not select Reset. Recheck afterward; no repair success assumed.");}
            catch(Exception){Write("[desktop] Could not open Windows settings. Use Installed apps > Codex > Advanced options > Repair, if available.");}
        }
        private async void CheckDesktop(bool readOnlyReplay=false)
        {
            if(!DesktopCanCheck())return;
            StopDesktopRefresh();desktopRecoveryPending=false;desktopRecoveryAttempts=0;desktopRefreshDue=Int64.MaxValue;desktopVerifiedRoute=null;desktopTone="neutral";long desktopGeneration=desktopGuard.Begin();
            codexDesktopMonitoringStopped=false;
            var own=new CancellationTokenSource();active=own;desktopChecking=true;desktopRegistration=null;desktopRepairSuggested=false;cancel.Enabled=true;BeginActivity("desktop",false,"Checking official Desktop registration");SetActivityProgress(0,8,false);RenderUpdate();
            try
            {
                var result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(closing)return;
                desktopRegistration=DesktopActivation.SelectId(result);
                desktopTone=desktopRegistration==null?"error":"warning";
                desktopEvidence=desktopRegistration==null?"Desktop verification expired or unavailable.":"Desktop found; connection not verified.";
                WriteActivity(desktopRegistration==null?"Official Desktop registration unavailable.":"Official Desktop registration found. No app opened.");
                SetActivityProgress(1,8,false);SetActivityStep("Checking Windows package health");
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
                SetActivityProgress(2,8,false);SetActivityStep("Inspecting Desktop runtime");
                ProbeResult audit=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.RuntimeAudit(),15000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();WriteActivity(DesktopActivation.RuntimeAuditSummary(audit));
                SetActivityProgress(3,8,false);SetActivityStep("Checking Windows network access");
                // The Desktop broker does not inherit launcher CLI settings. Inspect the OS-configured route only; this cannot establish Desktop session authentication.
                var endpoints=new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")};
                RouteProfile profile=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(readOnlyReplay&&!profile.CanResumeInterruptedCheck("System"))
                {desktopTone="warning";desktopEvidence=RouteProfile.InterruptedRouteNeedsConfirmation;WriteActivity("[desktop] "+desktopEvidence);return;}
                WriteActivity("Windows configured route: "+profile.Description+" | TLS verification enabled");
                if(openBotManual.Checked&&profile.IsDirect)
                    WriteActivity("OpenBot-only proxy is not used by Codex Desktop. The Desktop check is using the route configured in Windows.");
                bool listener=await Task.Run(delegate{return profile.CheckLocalListener(1500,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!listener)
                {
                    if(WatchInitialCodexDesktopTransport(profile,health,desktopGeneration,own.Token))return;
                    desktopTone="error";desktopEvidence="Configured local proxy is unavailable.";WriteActivity("Configured local proxy is unavailable; no route change attempted.");return;
                }
                int completed=4;SetActivityProgress(completed,8,false);
                foreach(var endpoint in endpoints)
                {
                    SetActivityStep("Checking Windows network access • "+endpoint.Host);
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
                    if(!probe.Reachable)
                    {
                        if(probe.MayObserveSameRoute&&WatchInitialCodexDesktopTransport(profile,health,desktopGeneration,own.Token))return;
                        desktopTone="error";desktopEvidence=probe.ExitCode==28?"Network request timed out. Review diagnostic details.":"Windows network check failed; Desktop session not verified.";return;
                    }
                    SetActivityProgress(++completed,8,false);
                }
                SetActivityStep("Checking bundled Desktop engine");
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!profile.SameRoute(current))throw new InvalidOperationException("Windows route changed during diagnostics.");
                ProcessStartInfo bundled=DesktopActivation.BundledDoctor();
                profile.Apply(bundled);
                ProbeResult nativeDoctor=await Task.Run(delegate{return DiagnosticRunner.Run(bundled,65000,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                WriteActivity(DesktopActivation.BundledDoctorSummary(nativeDoctor));
                SetActivityProgress(7,8,false);
                SetActivityStep("Inspecting recent Desktop diagnostics");
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string evidence=await Task.Run(delegate{return DesktopActivation.RecentLogEvidence(local,DateTime.UtcNow,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                WriteActivity(evidence);
                SetActivityProgress(8,8,false);
                desktopEvidence="Windows HTTPS verified; Desktop session not verified.";
                RouteProfile finalRoute=await Task.Run(delegate{return RouteProfile.Select("System",null,endpoints);},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!profile.SameRoute(finalRoute)){LoseDesktopReadiness("Configured route changed. Verify again.","warning");return;}
                bool nativeConfirmed;ProviderDiagnostics.CodexJsonSummary(nativeDoctor,out nativeConfirmed);
                if(nativeDoctor.ExitCode==91||nativeDoctor.ExitCode==92||nativeDoctor.ExitCode==93)desktopEvidence="Desktop engine verification incomplete; see diagnostics.";
                else if(health=="ok"&&nativeConfirmed&&desktopGuard.TryComplete(desktopGeneration))
                {RecordDesktopNetworkSuccess(profile);}
                else
                {
                    if(ProviderDiagnostics.CodexMayArmInitialRecovery(nativeDoctor,false)&&WatchInitialCodexDesktopTransport(profile,health,desktopGeneration,own.Token))return;
                    desktopTone="warning";desktopEvidence="Desktop found; connection not verified.";
                }
                desktopRepairSuggested=false;
                // Public HTTPS and the app process are distinct from the authenticated Desktop transport.
                WriteActivity("Public HTTPS passed. Review bundled engine and runtime evidence separately; no package reset or configuration change performed.");
                WriteActivity("Desktop connection check finished. No graphical app opened. The separate Open action requires verified engine readiness.");
            }
            catch(OperationCanceledException){if(!codexDesktopMonitoringStopped){desktopTone="neutral";desktopEvidence="Cancelled";}}
            catch(Exception){if(!codexDesktopMonitoringStopped){desktopTone="error";desktopEvidence=desktopRegistration==null?"Desktop verification expired or unavailable.":"Windows network check failed; Desktop session not verified.";if(!closing)WriteActivity("Desktop diagnostic failed; no alternate route attempted.");}}
            finally{EndActivity(desktopTone=="neutral"?"Cancelled":desktopEvidence);desktopChecking=false;active=null;own.Dispose();if(!closing){cancel.Enabled=false;RenderUpdate();}}
        }
        private async void OpenDesktop(bool explicitHome)
        {
            if(!DesktopCanOpen())return;
            if(!explicitHome&&MessageBox.Show(this,L("Windows opens the registered Codex app using its own network settings. The launcher cannot verify Desktop proxy inheritance, login or connection. Existing sessions are not restarted. Open the app?"),L("Open Codex Desktop"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            if(!DesktopCanOpen())return;
            StopDesktopRefresh();
            codexDesktopMonitoringStopped=false;
            var own=new CancellationTokenSource();active=own;desktopChecking=true;
            desktopLaunchEvidence=null;
            BeginActivity("desktop",false,"Opening official Desktop");
            scan.Enabled=daily.Enabled=readinessButton.Enabled=false;cancel.Enabled=true;RenderUpdate();
            try
            {
                // Resolve the current registration for each explicit activation; cached IDs can become stale after updates.
                ProbeResult result=await Task.Run(delegate{return DiagnosticRunner.Run(DesktopActivation.Discovery(),15000,own.Token);},own.Token);
                string id=DesktopActivation.SelectId(result);
                own.Token.ThrowIfCancellationRequested();
                if(closing||mode.Text=="Manual")return;
                if(id==null||!String.Equals(id,desktopRegistration,StringComparison.OrdinalIgnoreCase)||!desktopGuard.IsFresh()||desktopVerifiedRoute==null)
                {
                    desktopGuard.Invalidate();desktopVerifiedRoute=null;desktopTone="error";desktopRegistration=null;desktopEvidence="Desktop verification expired or unavailable.";WriteActivity("[desktop] Official Desktop registration unavailable; no CLI fallback.");
                    return;
                }
                RouteProfile checkedRoute=desktopVerifiedRoute;
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select("System",null,new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")});},own.Token);
                own.Token.ThrowIfCancellationRequested();
                if(!desktopGuard.IsFresh()||checkedRoute!=desktopVerifiedRoute||!checkedRoute.SameRoute(current)){desktopGuard.Invalidate();desktopVerifiedRoute=null;desktopTone="warning";desktopEvidence="Configured route changed. Verify again.";return;}
                Task<uint> activation=DesktopActivation.RequestAsync(id,own.Token);
                desktopActivationPending=activation;
                Task deadline=Task.Delay(20000,own.Token);
                if(await Task.WhenAny(activation,deadline)!=activation)
                {
                    // The Windows broker might still complete an already-issued request.
                    // Observe a later fault; never restart the app or kill an existing session.
                    GC.KeepAlive(activation.ContinueWith(t=>GC.KeepAlive(t.Exception),TaskContinuationOptions.OnlyOnFaulted));
                    own.Token.ThrowIfCancellationRequested();
                    desktopLaunchEvidence="Desktop activation response timed out; app may still open.";
                    WriteActivity("[desktop] Activation broker did not respond within 20 seconds. Check the official app; no duplicate activation attempted.");return;
                }
                uint processId=await activation;
                own.Token.ThrowIfCancellationRequested();
                if(closing)return;
                desktopRegistration=id;
                RecordDesktopLaunchObservation(processId,null);
                WriteActivity("Official graphical app activation accepted. No CLI launched; Desktop network and model status not verified.");
                if(processId!=0)
                {
                    await Task.Delay(1500,own.Token);
                    if(closing)return;
                    string observation=await Task.Run(delegate{return managedCliPreview?DesktopActivation.ObserveRegisteredProcess(processId,id):DesktopActivation.ObserveProcess(processId);},own.Token);
                    own.Token.ThrowIfCancellationRequested();
                    WriteActivity("[desktop] Activation process: "+observation);
                    if(managedCliPreview)desktopLaunchEvidence="Windows accepted Desktop activation. Actual Desktop connection remains unverified.";
                    if(observation=="not running")
                    {
                        RecordDesktopLaunchObservation(processId,observation);
                        WriteActivity("[desktop] Activation process may have handed off to another instance. No crash or connectivity success inferred.");
                    }
                }
                // Give the official client time to initialize and capture actual startup evidence.
                SetActivityStep("Inspecting recent Desktop diagnostics");
                await Task.Delay(3500,own.Token);
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string evidence=await Task.Run(delegate{return DesktopActivation.RecentLogEvidence(local,DateTime.UtcNow,own.Token);},own.Token);
                own.Token.ThrowIfCancellationRequested();WriteActivity(evidence);
                WriteActivity("Desktop opened by explicit action; verify an actual response or inspect the client error. No model request sent by launcher.");
            }
            catch(OperationCanceledException){if(desktopLaunchEvidence==null)desktopLaunchEvidence="Cancelled";}
            catch(Exception ex){if(!codexDesktopMonitoringStopped)desktopLaunchEvidence="Desktop activation failed. Use the official Start menu.";if(!closing)WriteActivity("[desktop] Activation failed: "+ex.GetType().Name+"; HRESULT 0x"+unchecked((uint)ex.HResult).ToString("X8")+"; no alternate executable launched.");}
            finally
            {
                EndActivity(desktopLaunchEvidence??desktopEvidence);
                desktopChecking=false;active=null;own.Dispose();
                if(desktopActivationPending!=null&&desktopActivationPending.IsCompleted){GC.KeepAlive(desktopActivationPending.Exception);desktopActivationPending=null;}
                if(!closing){scan.Enabled=daily.Enabled=readinessButton.Enabled=true;cancel.Enabled=false;RenderUpdate();}
            }
        }
        private async void Launch()
        {
            if(active!=null||updating||launchPending||CurrentCheck.DisconnectPending)return;
            string selectedTool = tool.Text == "Codex CLI" ? "codex" : "claude";
            if(selectedTool=="claude"&&!CanOpenCli(claudeState))return;
            bool readinessConfirmed=DailyLaunchPolicy.CanLaunchAfterCheck(selectedTool,guard.IsFresh(),verifiedAuth,verifiedDoctor);
            if(!guard.IsFresh()){RecordLaunchFailure("Check expired. Verify again.","verification expired before open");return;}
            if(selectedTool=="codex"&&(!readinessConfirmed||verifiedWebsiteWarning))
                if(MessageBox.Show(this,L("Required checks are not confirmed. Open the official CLI for manual troubleshooting only?"),L("Unconfirmed readiness"),MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
            await LaunchVerified();
        }
        private async Task LaunchVerified()
        {
            if(launchPending||CurrentCheck.DisconnectPending)return;
            if(CurrentCheck==claudeState&&!CanOpenCli(claudeState))return;
            if (verifiedRoute == null || !guard.IsFresh()) { RecordLaunchFailure("Check expired. Verify again.","verification unavailable before launch"); return; }
            string launchClient=CurrentCheck==codexState?"codex":"claude";
            int disconnectGeneration=DisconnectGeneration(launchClient);
            if(managedCliPreview)managedPendingLaunch=launchClient;
            launchPending=true;RenderUpdate();
            try
            {
                string executable=verifiedExe,project=verifiedFolder,path=verifiedSearchPath;
                RouteProfile initial=verifiedRoute;
                ProcessStartInfo psi=await Task.Run(delegate{var p=CliPathGuard.Create(executable,"",true,project,path);initial.Apply(p);if(launchClient=="claude")ProviderDiagnostics.UseOfficialClaudeAccount(p);return p;});
                if(closing||(managedCliPreview&&disconnectGeneration!=DisconnectGeneration(launchClient)))return;
                if(verifiedRoute!=initial||!guard.IsFresh()){RecordLaunchFailure("Check expired. Verify again.","verification invalidated during launch preparation");return;}
                var destinations=tool.Text=="Codex CLI"?new[]{new Uri("https://chatgpt.com/"),new Uri("https://auth.openai.com/")}:new[]{new Uri("https://api.anthropic.com/"),new Uri("https://claude.ai/")};
                string chosenMode=mode.Text,chosenProxy=proxy.Text;
                RouteProfile expected=verifiedRoute;
                RouteProfile current=await Task.Run(delegate{return RouteProfile.Select(chosenMode,chosenProxy,destinations);});
                if(closing||(managedCliPreview&&disconnectGeneration!=DisconnectGeneration(launchClient)))return;
                if(verifiedRoute!=expected||mode.Text!=chosenMode||proxy.Text!=chosenProxy||!guard.IsFresh()){RecordLaunchFailure("Check expired. Verify again.","verification invalidated during launch route check");return;}
                if(!expected.SameRoute(current)){Write("["+ (tool.SelectedIndex==1?"claude":"codex")+"] CLI launch stopped: configured route changed.");Invalidate("Configured route changed. Verify again.");return;}
                if(managedCliPreview)
                {
                    string launchTargetType=String.Equals(Path.GetExtension(executable),".cmd",StringComparison.OrdinalIgnoreCase)?"Windows command shim (cmd.exe)":"native executable";
                    Write("["+launchClient+"] CLI launch target type: "+launchTargetType+"; root and descendant processes are tracked separately.");
                    var managedOwner=CurrentCheck;
                    var session=ownedCli.Start(managedOwner==codexState?"codex":"claude",psi,CancellationToken.None);
                    managedObservations.Add(session,managedOwner);
                    managedOwner.Session="Latest CLI process is running; model connectivity is not continuously verified.";
                    sessionStatus.Text=managedOwner.Session;
                    status.Text="CLI process started. Actual account and model status are shown by the official client.";
                    Write("Managed CLI started; existing sessions not modified.");
                    return;
                }
                Task<int?> observation;
                var watch=new CancellationTokenSource();
                try{DiagnosticRunner.StartInteractiveTracked(psi,watch.Token,out observation);}
                catch{watch.Dispose();throw;}
                ClientCheck owner=CurrentCheck;
                if(owner.SessionWatch!=null)owner.SessionWatch.Cancel();
                owner.SessionWatch=watch;
                int request=++owner.LaunchGeneration;
                owner.Session="Latest CLI process is running; model connectivity is not continuously verified.";
                if(CurrentCheck==owner)sessionStatus.Text=owner.Session;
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
            finally{managedPendingLaunch=null;launchPending=false;if(!closing)RenderUpdate();}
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

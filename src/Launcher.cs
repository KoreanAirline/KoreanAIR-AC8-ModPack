using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using KoreanAIR;

partial class Launcher : Form {
 const string ElevatedLaunch="--launch-elevated";
 string root; State state;
 readonly UiLanguage ui=new UiLanguage();
 readonly TabControl tabs=new LauncherTabs{Name="settingsTabs",Dock=DockStyle.Fill,Margin=new Padding(0)};
 readonly Label message=new Label{Name="launcherStatus",AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(0,12,0,0),Padding=new Padding(12,8,12,8),Tag="muted"};
 readonly ToolTip help=new ToolTip();
 System.Windows.Forms.Timer fgStatusTimer;
 internal Action<string,MessageBoxIcon> Dialog;
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [STAThread] static int Main(string[] args) {
  if(args.Length>0&&args[0]=="--mouse-input-worker")return MouseInputWorker.Run(args);
  try {
   string r=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
   if(args.Length>0) {
    if(args[0]=="--launch") return LaunchAsAdministrator(r)?0:1223;
    else if(args[0]==ElevatedLaunch) {
     if(args.Length!=2)throw new ArgumentException("Invalid command line.");
     using(var identity=WindowsIdentity.GetCurrent()) {
      VerifyElevatedLaunchIdentity(IsAdministrator(identity),identity.User.Value,args[1]);
     }
     var language=new UiLanguage();
     ConfigureLaunchNotices(language,(text,icon)=>MessageBox.Show(text,Core.Brand,MessageBoxButtons.OK,icon));
     Core.Launch(r);
    }
    else if(args[0]=="--suspend") Core.Suspend(r,true);
    else if(args[0]=="--resume") Core.Suspend(r,false);
    else if(args[0]=="--verify") {
     Core.VerifyGame(r);var s=Core.ReadState(r);if(s==null)throw new Exception("Missing installation");
     foreach(var f in s.files.Where(x=>!x.mutable)) {
      bool parked=s.suspended&&(f.path.EndsWith("/dinput8.dll")||f.path.EndsWith("/dwmapi.dll")||f.path.EndsWith("/pakchunk0-Windows_999_P.pak")||(s.sharedRuntime&&f.path==Core.Mod+"Scripts/main.lua"));
      string p=Core.Safe(r,parked?Core.Folder+"/Disabled/"+f.path:f.path);
      if(!File.Exists(p)||Core.HashFile(p)!=f.hash)throw new Exception("Changed file: "+f.path);
     }
    } else throw new Exception("Invalid command line.");
    return 0;
   }
   try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch{}
   Application.EnableVisualStyles();Application.Run(new Launcher(r));return 0;
  } catch(Exception ex) {
   try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"KoreanAIR_AC8_Launcher_error.txt"),ex.ToString());}catch{}
   if(args.Length==0||args[0]==ElevatedLaunch)MessageBox.Show(new UiLanguage().Error(ex),Core.Brand,MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;
  }
 }
 static bool IsAdministrator(WindowsIdentity identity) { return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator); }
 static void VerifyElevatedLaunchIdentity(bool administrator,string actualSid,string expectedSid) {
  if(!administrator)throw new InvalidOperationException("Administrator approval is required to start the modded game.");
  if(!String.Equals(actualSid,expectedSid,StringComparison.Ordinal))throw new InvalidOperationException("Approve administrator access using the Windows account that opened KoreanAIR. The game uses that account's saved data.");
 }
 static ProcessStartInfo ElevatedLaunchRequest(string launcher,string root,string userSid) {
  return new ProcessStartInfo(launcher,ElevatedLaunch+" "+userSid){WorkingDirectory=root,UseShellExecute=true,Verb="runas"};
 }
 static bool LaunchAsAdministrator(string root) {
  using(var identity=WindowsIdentity.GetCurrent()) {
   if(IsAdministrator(identity)){Core.Launch(root);return true;}
   if(Core.Running(root))throw new InvalidOperationException("ACE COMBAT 8 is already running.");
   var request=ElevatedLaunchRequest(Application.ExecutablePath,root,identity.User.Value);
   try {using(var launch=Process.Start(request))return true;}
   catch(Win32Exception ex) {if(ex.NativeErrorCode==1223)return false;throw;}
  }
 }
 static void ConfigureLaunchNotices(UiLanguage language,Action<string,MessageBoxIcon> dialog) {
  Core.SubtitleFallbackNotice=details=>dialog(language.T("The current game subtitle data is not verified by this translation build. The previous translation archive has been removed and the game will use its original subtitles. Other selected modules remain enabled.\n\n","현재 게임의 자막 데이터는 이 번역 빌드에서 확인되지 않았습니다. 이전 번역 파일을 제외하고 게임 원본 자막으로 실행합니다. 선택한 다른 기능은 유지됩니다.\n\n")+details,MessageBoxIcon.Warning);
  Core.InputCompatibilityNotice=key=>dialog(language.T("The saved game settings assign the same key to more than one throttle action. Acceleration and braking may be applied together.\n\nIn the game's key settings, keep Accelerate and Decelerate on separate keys (defaults: Left Shift / Left Ctrl), and clear any duplicate binding for 'Accelerate + Decelerate'.\n\nLaunch will continue without changing your settings.\nConflicting key: ","저장된 게임 설정에서 가속·감속 관련 동작에 같은 키가 지정돼 있습니다. 가속과 감속이 함께 입력될 수 있습니다.\n\n게임 안의 키 설정에서 가속과 감속은 서로 다른 키로 두고(기본: 왼쪽 Shift / 왼쪽 Ctrl), ‘가속+감속’의 중복 키 배정을 해제하세요.\n\n설정은 변경하지 않고 게임 실행을 계속합니다.\n중복된 키: ")+key,MessageBoxIcon.Warning);
 }
 public Launcher(string r) {
  UiWindow.SetBrandIcon(this);
  root=r;state=Core.ReadState(root);if(state==null)throw new Exception("Run the installer before opening this launcher.");
  Text=Core.Brand;AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  Font=new Font("Segoe UI",10);ClientSize=new Size(920,760);MinimumSize=new Size(800,610);StartPosition=FormStartPosition.CenterScreen;
  Dialog=(text,icon)=>MessageBox.Show(this,text,Core.Brand,MessageBoxButtons.OK,icon);
  ConfigureLaunchNotices(ui,(text,icon)=>Dialog(text,icon));
  var layout=new TableLayoutPanel{Name="launcherLayout",Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=1,RowCount=4};
  layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(layout);
  var header=new TableLayoutPanel{Name="launcherHeader",Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,Margin=new Padding(0,0,0,18)};
  header.RowCount=1;header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));
  var identity=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=3,Margin=new Padding(0,0,12,0)};
  identity.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<3;i++)identity.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  var eyebrow=new Label{Text="KOREANAIR / MOD LAUNCHER",AutoSize=true,Font=new Font("Segoe UI",8.5F,FontStyle.Bold),Margin=new Padding(0,0,0,4),Tag="accent"};identity.Controls.Add(eyebrow,0,0);
  var title=new Label{Text="ACE COMBAT 8",AutoSize=true,Dock=DockStyle.Fill,Font=new Font("Segoe UI",24,FontStyle.Bold),Margin=new Padding(0,0,0,3)};identity.Controls.Add(title,0,1);
  var caption=new Label{AutoSize=true,Dock=DockStyle.Top,Margin=new Padding(0),Tag="muted"};ui.Bind(caption,"Play, tune your cockpit, and keep your mods up to date.","게임 실행부터 조종 설정, 모드 업데이트까지 한곳에서.");identity.Controls.Add(caption,0,2);header.Controls.Add(identity,0,0);
  var language=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,ColumnCount=1,Margin=new Padding(0)};
  language.RowCount=2;language.RowStyles.Add(new RowStyle(SizeType.AutoSize));language.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  language.Controls.Add(new Label{Text="Language / 언어",AutoSize=true,Font=new Font("Segoe UI",9),Margin=new Padding(0,4,0,4),Tag="muted"},0,0);language.Controls.Add(ui.Selector(),0,1);header.Controls.Add(language,1,0);
  layout.Controls.Add(header,0,0);layout.Controls.Add(tabs,0,2);layout.Controls.Add(message,0,3);
  Play();ControlsTab();CrosshairTab();DisplayTab();FrameGenerationTab();SubtitlesTab();Manage();SupportTab();Status("Settings are saved on this PC.","설정은 이 PC에 저장됩니다.");
  InitializeUpdates(layout);LauncherTheme.Apply(this);ui.OnChange(()=>tabs.Invalidate());
  HandleCreated+=(s,e)=>LauncherTheme.DarkTitleBar(this);
  Shown+=(s,e)=>UiWindow.Fit(this);ResizeEnd+=(s,e)=>UiWindow.Fit(this);
 }
 TableLayoutPanel Tab(string name,string ko) {
  var page=new LauncherPage{Name=name,BackColor=LauncherTheme.Surface,AutoScroll=true,Padding=new Padding(20)};ui.Bind(page,name,ko);tabs.TabPages.Add(page);
  var body=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=new Padding(0)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));page.Controls.Add(body);return body;
 }
 void Row(TableLayoutPanel body,Control c){c.Dock=DockStyle.Top;int row=body.RowCount++;body.RowStyles.Add(new RowStyle(SizeType.AutoSize));body.Controls.Add(c,0,row);}
 Label Paragraph(TableLayoutPanel p,string en,string ko){var l=new Label{AutoSize=true,Margin=new Padding(0,4,0,16),Tag="muted"};ui.Bind(l,en,ko);Row(p,l);return l;}
 FlowLayoutPanel Actions(TableLayoutPanel p){var flow=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,10,0,12),WrapContents=true};Row(p,flow);return flow;}
 Button Button(FlowLayoutPanel p,string name,string en,string ko,Action action){var b=new Button{Name=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(160,42),Padding=new Padding(14,7,14,7),Margin=new Padding(0,0,12,6),Tag=name.StartsWith("save",StringComparison.Ordinal)||name=="playMods"?"primary":null};ui.Bind(b,en,ko);p.Controls.Add(b);b.Click+=(s,e)=>Run(action);return b;}
 void Run(Action action){try{ValidateChildren();action();}catch(Exception ex){Dialog(ui.Error(ex),MessageBoxIcon.Error);}}
 void Status(string en,string ko){ui.Bind(message,en,ko);}
 PrecisionSetting Number(TableLayoutPanel p,string name,string en,string ko,decimal value,decimal low,decimal high,int places,decimal step){var setting=new PrecisionSetting(ui,name,en,ko,value,low,high,places,step,help);Row(p,setting);return setting;}
 static decimal Value(Dictionary<string,string> d,string k,decimal def){decimal n;return d.ContainsKey(k)&&Decimal.TryParse(d[k],NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:def;}
 static string V(PrecisionNumber n){n.Commit();return n.Value.ToString(CultureInfo.InvariantCulture);}
 CheckBox Check(TableLayoutPanel p,string name,string en,string ko,bool value){var c=new CheckBox{Name=name,AutoSize=true,Checked=value,Margin=new Padding(0,5,0,12)};ui.Bind(c,en,ko);Row(p,c);return c;}
 void Play(){
  var p=Tab("Play","플레이");
  var hero=Card(p);var ready=new Label{AutoSize=true,Font=new Font("Segoe UI",18,FontStyle.Bold),Margin=new Padding(0,0,0,8)};ui.Bind(ready,"Ready for takeoff","출격 준비 완료");Row(hero,ready);
  var installed=Paragraph(hero,"","");installed.Tag="accent";
  ui.Bind(installed,()=>ui.T("Installed: ","설치된 기능: ")+String.Join(" · ",new[]{state.campaign?ui.T("Korean subtitles","한국어 자막"):null,state.mouse?ui.T("Mouse flight","마우스 조종"):null,state.display?ui.T("Screen & camera","화면·카메라"):null}.Where(x=>x!=null)));
  Paragraph(hero,"Open Steam before playing. Approve the Windows administrator prompt to start the game with mods in offline mode.","Steam을 켠 상태에서 실행하세요. Windows 관리자 권한을 승인하면 모드를 적용해 오프라인으로 시작합니다.");
  if(state.mouse)Paragraph(hero,"Mouse flight automatically uses Expert controls, including starts from ACE8 Mod Launcher in Modded mode.","마우스 조종 사용 시 Expert 조작 방식을 자동 적용합니다. ACE8 Mod Launcher의 Modded 실행에도 적용됩니다.");
  if(!Core.IsTestedGame(root))Paragraph(hero,"This game update has not been verified with this mod build. Some features may not work until a mod update is available. Version numbers do not block installation or launch; native code checks still protect each feature.","현재 게임 업데이트는 이 모드 빌드에서 아직 검증하지 않았습니다. 모드 업데이트 전까지 일부 기능이 작동하지 않을 수 있습니다. 버전 번호 때문에 설치·실행을 막지는 않으며, 기능별 실제 코드 검사는 유지됩니다.");
  var launch=Button(Actions(hero),"playMods","Play with selected mods","선택한 모드로 게임 실행",()=>{
   if(!Core.IsTestedGame(root))Dialog(ui.T("This game update has not been verified yet. Some mod features may not work until the mod is updated. Launch will continue; unmatched native functions are not modified.","아직 이 게임 업데이트에 맞춘 모드 검증이 끝나지 않았습니다. 업데이트 전까지 일부 모드 기능이 작동하지 않을 수 있습니다. 게임 실행은 계속하며, 실제 코드가 맞지 않는 기능은 적용하지 않습니다."),MessageBoxIcon.Warning);
   if(!LaunchAsAdministrator(root)){Status("Game launch canceled.","게임 실행을 취소했습니다.");return;}
   Status("Game launch requested.","게임 실행을 요청했습니다.");RefreshMode();
  });launch.MinimumSize=new Size(260,48);launch.Font=new Font("Segoe UI",11,FontStyle.Bold);
  var standard=Card(p);var heading=new Label{AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold),Margin=new Padding(0,0,0,8)};ui.Bind(heading,"Standard & online play","기본·온라인 플레이");Row(standard,heading);
  if(state.sharedRuntime)Paragraph(standard,"This installation shares a loader with other mods. This button disables only KoreanAIR controls, display and subtitles; the shared loader and other mods remain installed.\nUse your other mod manager to disable all mods before standard / online play.","다른 모드와 로더를 공유 중입니다. 아래 버튼은 KoreanAIR 조종·화면·자막만 끄며 공용 로더와 다른 모드는 보존합니다.\n기본·온라인 플레이 전에는 사용하는 모드 관리자에서 나머지 모드도 모두 꺼 주세요.");
  else Paragraph(standard,"For standard / online play, disable this pack before opening the game in Steam.\nThis removes this pack's loaders and subtitle archive from active game paths.","기본·온라인 플레이는 아래 버튼으로 모드를 끈 뒤 Steam에서 실행하세요.\n이 모드의 로더와 자막 파일을 게임이 읽는 위치에서 제외합니다.");
  var toggle=Button(Actions(standard),"standardPlay","","",()=>{Core.Suspend(root,!Core.ReadState(root).suspended);state=Core.ReadState(root);if(state.sharedRuntime&&state.suspended)Status("KoreanAIR features disabled. Other mods remain active.","KoreanAIR 기능을 껐습니다. 다른 모드와 공용 로더는 유지됩니다.");else Status(state.suspended?"Pack disabled. Open the game normally in Steam.":"Pack enabled for offline launch.",state.suspended?"모드를 껐습니다. Steam에서 게임을 실행하세요.":"오프라인 모드 실행을 사용할 수 있습니다.");RefreshMode();});
  ui.Bind(toggle,()=>state.suspended?ui.T("Resume mod pack","모드 다시 사용"):state.sharedRuntime?ui.T("Disable KoreanAIR features only","KoreanAIR 기능만 끄기"):ui.T("Disable pack for standard play","기본·온라인 플레이용 모드 끄기"));
 }
 TableLayoutPanel Card(TableLayoutPanel parent){var card=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Padding=new Padding(18,16,18,10),Margin=new Padding(0,0,0,16),Tag="card"};card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Row(parent,card);return card;}
 void ControlsTab(){
  var p=Tab("Controls","조종");if(!state.mouse){Paragraph(p,"Mouse flight is not installed. Add it in Installation.","마우스 조종이 설치되지 않았습니다. 설치 탭에서 추가하세요.");return;}
  Paragraph(p,"Mouse flight automatically uses Expert flight controls. No manual game-setting change is needed. This also applies when starting from ACE8 Mod Launcher in Modded mode. Screen & camera without Mouse flight keeps your original control mode.","마우스 비행 조종은 Expert 조작 방식을 자동으로 사용합니다. 게임 설정을 직접 바꿀 필요가 없으며, ACE8 Mod Launcher의 Modded 실행에도 적용됩니다. 마우스 조종 없이 화면·카메라만 사용하면 원래 조작 방식을 유지합니다.");
  var d=Core.ReadIni(Core.Config(root,"config.ini"),"control");
  var sensitivity=Number(p,"sensitivity","Mouse steering sensitivity","마우스 조종 감도",Value(d,"sensitivity",0.10M),0.01M,0.2M,3,0.001M);
  var invertAimY=Check(p,"invertAimY","Invert mouse aim Y axis","마우스 조준 Y축 반전",Value(d,"invert_aim_y",0)==1);
  var look=Number(p,"lookSensitivity","Free look sensitivity","자유 시점 감도",Value(d,"look_sensitivity",0.03M),0.01M,0.2M,3,0.001M);
  var zoom=Core.ReadIni(Core.Config(root,"config.ini"),"zoom");
  var zoomEnabled=Check(p,"zoomEnabled","Enable aim zoom (toggle)","조준 방향 확대 사용 (전환)",Value(zoom,"enabled",1)!=0);
  var zoomRatio=Number(p,"zoomRatio","Aim zoom magnification (×)","조준 방향 확대 배율 (×)",Value(zoom,"ratio",2),1,8,2,0.01M);
  ui.OnChange(()=>{string tip=ui.T("On by default. Click Right mouse button to look toward the mouse aim and zoom in; click again to return, including during Alt free look. Smooth 140 ms transitions. Default: 2×. Alt keeps zoom while looking around; release Alt to return smoothly toward mouse aim.","기본으로 켜져 있습니다. 마우스 오른쪽 버튼을 한 번 누르면 마우스 조준 방향을 확대하고, Alt 자유 시점 중에도 다시 누르면 돌아옵니다. 140ms 동안 부드럽게 전환됩니다. 기본 배율: 2배. Alt로 주변을 볼 때도 확대를 유지하며, Alt를 놓으면 조준 방향으로 부드럽게 돌아옵니다.");help.SetToolTip(zoomEnabled,tip);help.SetToolTip(zoomRatio,tip);help.SetToolTip(zoomRatio.Slider,tip+" "+ui.T("Range: 1–8×; fine steps: 0.01×.","범위: 1~8배, 미세 조절: 0.01배."));help.SetToolTip(zoomRatio.Number,tip+" "+ui.T("Type a value and press Enter to confirm.","숫자를 입력한 뒤 Enter로 확정하세요."));});
  Paragraph(p,"Aim zoom follows the mouse steering target during flight. Press its key once to zoom; press again to return.\nIt works with Mouse flight even when Screen & camera is off. Change its key below.","비행 중 마우스 조종 목표 방향을 확대합니다. 확대 키를 한 번 누르면 확대하고, 다시 누르면 돌아옵니다.\n화면·카메라 설정을 꺼도 마우스 조종 모듈에서 사용할 수 있습니다. 확대 키는 아래에서 변경하세요.");
  Paragraph(p,"Saved changes apply automatically while playing. WASD remains direct aircraft control.\nSet the game's flight and target-selection keys in its controls menu. Default throttle keys: Left Shift to accelerate, Left Ctrl to brake. If Shift also brakes, clear its duplicate binding from 'Accelerate + Decelerate'.","저장하면 게임 중에도 자동으로 적용됩니다. WASD는 기체 직접 조종을 유지합니다.\n게임의 비행·타겟 선택 키는 게임 안의 조작 설정에서 변경하세요. 기본 가속은 왼쪽 Shift, 감속은 왼쪽 Ctrl입니다. Shift로 감속도 된다면 ‘가속+감속’의 중복 Shift 배정을 해제하세요.");
  var bindings=Hotkeys(p);
  Button(Actions(p),"saveControls","Save controls & keys","조종·키 설정 저장",()=>{var keyValues=ReadHotkeys(bindings);Core.WriteIni(Core.Config(root,"config.ini"),"keys",keyValues);Core.WriteIni(Core.Config(root,"config.ini"),"control",new Dictionary<string,string>{{"sensitivity",V(sensitivity.Number)},{"look_sensitivity",V(look.Number)},{"invert_aim_y",invertAimY.Checked?"1":"0"}});Core.WriteIni(Core.Config(root,"config.ini"),"zoom",new Dictionary<string,string>{{"enabled",zoomEnabled.Checked?"1":"0"},{"ratio",V(zoomRatio.Number)}});Status("Controls, zoom and keys saved; changes apply automatically in the game.","조종·확대·키 설정을 저장했습니다. 게임 중 자동으로 적용됩니다.");});
 }
 void RefreshMode(){state=Core.ReadState(root);ui.Change(ui.Language,false);}
 string Geometry(out bool ok){var layout=DisplayTopology.ReadPhysical();ok=layout.CanSpan;return Geometry(layout);}
 string Geometry(DisplayTopology.Layout layout){
  if(layout.CanSpan){var b=layout.SpanBounds;string area=ui.T("Game area: ","게임 표시 영역: ")+b.X+", "+b.Y+" · "+b.Width+" × "+b.Height;
   if(layout.Reason=="selected_bounds")area+="\n"+ui.T("The selected screens are not aligned. The yellow rectangle includes their gaps and unused desktop space. Choose different screens or change their Windows arrangement to change this area.","선택한 화면의 좌표·크기가 서로 다릅니다. 노란 사각형은 사이의 간격과 사용하지 않는 바탕 화면도 포함합니다. 다른 모니터를 선택하거나 Windows 배치를 바꾸면 영역이 달라집니다.");
   if(!String.IsNullOrEmpty(layout.SelectionDetails))area+="\n"+layout.SelectionDetails+"\n"+ui.T("Gaps L–C / C–R: ","간격 왼쪽–가운데 / 가운데–오른쪽: ")+layout.LeftGap+" / "+layout.RightGap+ui.T(" px; top offsets L / R: "," 픽셀; 위쪽 차이 왼쪽 / 오른쪽: ")+layout.LeftTop+" / "+layout.RightTop;
   return area;
  }
  if(layout.Monitors.Length==1&&layout.Monitors[0].Bounds.Height>0&&(double)layout.Monitors[0].Bounds.Width/layout.Monitors[0].Bounds.Height>2.3){
   var r=layout.Monitors[0].Bounds;
   return ui.T("Windows exposes one wide display: ","Windows에 와이드 모니터 1대로 표시됩니다: ")+r.Width+" × "+r.Height+"\n"+ui.T("This can be an ultrawide display or NVIDIA Surround. Three-monitor span is not needed.\nEnable screen & camera and select this native resolution in the game's borderless/fullscreen mode.","울트라와이드 모니터나 NVIDIA Surround는 이처럼 표시됩니다. 모니터 3대 확장은 필요 없습니다.\n화면·카메라 설정을 켜고 게임의 테두리 없는 창 / 전체 화면에서 위 해상도를 선택하세요.");
  }
  string reason;
  switch(layout.Reason){
   case "three_aligned_adjacent_monitors_required":reason=ui.T("Use Windows Extend mode with three equal-resolution displays touching side by side, with their top and bottom edges aligned. The main display can be any of the three.","Windows 확장 모드에서 해상도가 같은 모니터 3대의 위아래를 맞추고 좌우로 붙여 배치하세요. 주 모니터는 셋 중 어느 것이어도 됩니다.");break;
   case "selected_monitor_missing":reason=ui.T("A selected display is disconnected or missing. Refresh detection and choose all three displays again.","선택한 모니터가 연결되지 않았거나 없습니다. 다시 인식한 뒤 모니터 3대를 선택하세요.");break;
   case "selected_monitor_duplicate":case "selected_monitor_ambiguous":reason=ui.T("Choose a different connected display for each of Left, Center and Right.","왼쪽·가운데·오른쪽에 각각 다른 모니터를 선택하세요.");break;
   case "selected_monitors_not_aligned":reason=ui.T("Only the selected three displays are checked. Their resolution and Windows desktop edges must match; other displays and refresh rates do not disable this selection.","선택한 모니터 3대만 검사합니다. 해상도와 Windows 배치의 경계가 맞아야 하며, 다른 모니터나 주사율 때문에 선택이 막히지는 않습니다.")+"\n"+ui.T("Physical coordinates (pixels): ","실제 좌표(픽셀): ")+layout.SelectionDetails+"\n"+ui.T("Horizontal gap (+) / overlap (-), left-center / center-right: ","좌우 간격(+) / 겹침(-), 왼쪽-가운데 / 가운데-오른쪽: ")+layout.LeftGap+" / "+layout.RightGap+"; "+ui.T("top / bottom offset from center, left: ","가운데와의 위 / 아래 차이, 왼쪽: ")+layout.LeftTop+" / "+layout.LeftBottom+", "+ui.T("right: ","오른쪽: ")+layout.RightTop+" / "+layout.RightBottom+"\n"+ui.T("Enable Include gaps and different screen sizes to use the selected bounding area, or align them in Windows. Other displays can stay connected.","위의 ‘간격·해상도 차이를 포함해 선택 영역으로 확장’을 켜면 현재 배치로 사용할 수 있습니다. 다른 모니터를 끌 필요는 없습니다.");break;
   case "invalid_monitor_dimensions":reason=ui.T("The selected triple exceeds the supported 16384-pixel render dimensions.","모니터 3대를 합친 크기가 지원되는 렌더링 한계인 16384픽셀을 벗어납니다.");break;
   case "ambiguous_span_layout":case "duplicate_monitor_bounds":reason=ui.T("The display layout does not identify one safe triple. Check Windows display arrangement.","모니터 배치에서 사용할 모니터 3대를 확정할 수 없습니다. Windows 디스플레이 배치를 확인하세요.");break;
   default:reason=ui.T("Monitor layout could not be read. Check Windows display settings and refresh detection.","모니터 배치를 읽지 못했습니다. Windows 디스플레이 설정을 확인한 뒤 다시 인식하세요.");break;
  }
  return ui.T("Windows displays detected: ","Windows에서 인식한 모니터: ")+layout.Monitors.Length+"\n"+reason+"\n"+ui.T("Single-display FOV and ultrawide correction remain available.","단일 모니터 FOV와 울트라와이드 화면 보정은 사용할 수 있습니다.");
 }
 void DisplayTab(){
  var p=Tab("Screen & camera","화면·카메라");if(!state.display){Paragraph(p,"Screen & camera is not installed. Add it in Installation.","화면·카메라 기능이 설치되지 않았습니다. 설치 탭에서 추가하세요.");return;}
  var d=Core.ReadIni(Core.Config(root,"display.ini"),"display");var keys=new[]{"left_monitor","center_monitor","right_monitor"};var selected=keys.Select(k=>d.ContainsKey(k)?d[k]:"").ToArray();
  var manual=Check(p,"manualMonitorSelection","Choose the game displays manually","게임에 사용할 모니터 직접 선택",selected.Any(x=>!String.IsNullOrEmpty(x)));
  var bounds=Check(p,"spanBounds","Include gaps and different screen sizes","간격·해상도 차이를 포함해 선택 영역으로 확장",Value(d,"span_bounds",1)!=0);
  var diagram=new MonitorLayoutDiagram();Row(p,diagram);
  Paragraph(p,"The diagram shows your Windows desktop. Choose the three displays used for the game;\nGame center can differ from the Windows main display. This does not rearrange Windows displays.","그림은 Windows에 배치된 모니터입니다. 게임에 사용할 모니터 3대를 선택하세요.\n게임 가운데 모니터와 Windows 주 모니터는 달라도 됩니다. Windows 배치는 변경하지 않습니다.");
  var combos=new ComboBox[3];var roleEn=new[]{"Game left","Game center","Game right"};var roleKo=new[]{"게임 왼쪽","게임 가운데","게임 오른쪽"};
  for(int role=0;role<3;++role){var row=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=2};row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,35));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,65));var label=new Label{AutoSize=true};int r=role;ui.Bind(label,()=>ui.T(roleEn[r],roleKo[r]));row.Controls.Add(label,0,0);var combo=new ComboBox{Name=keys[role],DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top,DisplayMember="Label",ValueMember="Device"};combos[role]=combo;row.Controls.Add(combo,1,0);Row(p,row);}
  var geometry=Paragraph(p,"","");geometry.Name="displayGeometry";
  var enable=Check(p,"cameraEnabled","Enable screen & camera settings","화면·카메라 설정 사용",Value(d,"enabled",1)!=0);
  var span=Check(p,"spanEnabled","Span across three monitors (no NVIDIA Surround)","모니터 3대에 화면 확장 (NVIDIA Surround 불필요)",Value(d,"span",0)!=0);
  DisplayTopology.Layout desktop=null;bool filling=false;
  Func<string[]> selection=()=>manual.Checked?selected:new string[3];
  // Empty IDs in the INI mean automatic detection. An unfilled manual form
  // must not silently turn that detection back on for preview or saving.
  Func<DisplayTopology.Layout> currentLayout=()=>manual.Checked&&selected.All(String.IsNullOrEmpty)
   ?new DisplayTopology.Layout{Monitors=desktop.Monitors,Reason="selected_monitor_missing"}
   :DisplayTopology.Select(desktop.Monitors,selection(),bounds.Checked);
  Action validate=()=>{
   if(desktop==null)return;
   var layout=currentLayout();
   // Keep a saved span through a transient disconnect, but let the user turn
   // it off to save single-display settings without losing the monitor IDs.
   span.Enabled=layout.CanSpan||span.Checked;
   geometry.Text=Geometry(layout);
   if(!layout.CanSpan&&span.Checked)geometry.Text+="\n"+ui.T("Turn off three-monitor span to save single-display settings. Your monitor choices will be kept.","단일 화면 설정을 저장하려면 모니터 3대 확장을 끄세요. 선택한 모니터는 유지됩니다.");
   diagram.Monitors=desktop.Monitors;diagram.GameBounds=layout.CanSpan?(Rectangle?)layout.SpanBounds:null;bounds.Enabled=manual.Checked;
   var drawn=selection();
   if(!manual.Checked&&layout.CanSpan){drawn=new string[3];for(int role=0;role<3;++role){int x=layout.SpanBounds.Left+role*layout.SpanBounds.Width/3;var monitor=desktop.Monitors.FirstOrDefault(m=>m.Bounds.Left==x&&m.Bounds.Top==layout.SpanBounds.Top&&m.Bounds.Height==layout.SpanBounds.Height);drawn[role]=monitor==null?"":monitor.Device;}}
   diagram.Selection=drawn;diagram.Korean=ui.Language=="ko";diagram.Invalidate();for(int i=0;i<3;++i)combos[i].Enabled=manual.Checked;
  };
  Action refresh=()=>{desktop=DisplayTopology.ReadPhysical();filling=true;for(int role=0;role<3;++role){var combo=combos[role];combo.Items.Clear();combo.Items.Add(new MonitorChoice("",ui.T("Select a display…","모니터 선택…")));for(int i=0;i<desktop.Monitors.Length;++i){var m=desktop.Monitors[i];combo.Items.Add(new MonitorChoice(m.Device,"#"+(i+1)+" · "+m.Bounds.Width+" × "+m.Bounds.Height+(m.Primary?ui.T(" · Windows main"," · Windows 주 모니터"):"")));}int index=0;for(int i=1;i<combo.Items.Count;++i)if(String.Equals(((MonitorChoice)combo.Items[i]).Device,selected[role],StringComparison.OrdinalIgnoreCase))index=i;if(index==0&&!String.IsNullOrEmpty(selected[role])){combo.Items.Add(new MonitorChoice(selected[role],ui.T("Disconnected: ","연결되지 않음: ")+selected[role]));index=combo.Items.Count-1;}combo.SelectedIndex=index;}filling=false;validate();};
  for(int role=0;role<3;++role){int r=role;combos[role].SelectedIndexChanged+=(sender,e)=>{if(!filling){var choice=combos[r].SelectedItem as MonitorChoice;selected[r]=choice==null?"":choice.Device;validate();}};}
  manual.CheckedChanged+=(sender,e)=>validate();bounds.CheckedChanged+=(sender,e)=>validate();span.CheckedChanged+=(sender,e)=>validate();ui.OnChange(refresh);
  Button(Actions(p),"refreshDisplayDetection","Refresh monitor detection","모니터 다시 인식",()=>refresh());
  var fov=Number(p,"fov","FOV (16:9 reference)","시야각 FOV (16:9 기준)",Value(d,"fov",100),60,120,1,0.1M);
  var distance=Number(p,"cameraDistance","Chase camera distance","추적 카메라 거리",Value(d,"distance",3000),1500,6000,0,1);
  var height=Number(p,"cameraHeight","Chase camera height","추적 카메라 높이",Value(d,"height",600),0,1500,0,1);
  if(!state.mouse){distance.Enabled=height.Enabled=false;Paragraph(p,"Camera distance and height require Mouse flight.","카메라 거리·높이를 조절하려면 마우스 조종도 설치해야 합니다.");}
  Paragraph(p,"Enable screen & camera for automatic aspect correction in supported rendered scenes.\nFor one ultrawide display or NVIDIA Surround, leave triple span off and select its native\nresolution in the game's borderless/fullscreen mode. Save changes, then focus the game.","화면·카메라 설정을 켜면 지원하는 실시간 렌더링 장면의 비율을 자동 보정합니다.\n울트라와이드 모니터 1대나 NVIDIA Surround는 모니터 3대 확장을 끄고 게임의 테두리 없는 창 /\n전체 화면에서 기본 해상도를 선택하세요. 저장한 뒤 게임으로 돌아가면 적용됩니다.");
  Button(Actions(p),"saveDisplay","Save screen & camera","화면·카메라 설정 저장",()=>{
   refresh();
   // Allow disabling the entire feature with stored, disconnected devices.
   // Never persist an armed manual span with empty IDs as an automatic one.
   if(manual.Checked&&span.Checked&&(enable.Checked||selected.All(String.IsNullOrEmpty))&&!currentLayout().CanSpan){
    Status("Choose three connected displays or turn off three-monitor span. For uneven edges, allow gaps and different screen sizes.","연결된 서로 다른 모니터 3대를 선택하거나 모니터 3대 확장을 끄세요. 배치가 다르면 ‘간격·해상도 차이를 포함해 선택 영역으로 확장’을 켜세요.");
    return;
   }
   var values=new Dictionary<string,string>{{"enabled",enable.Checked?"1":"0"},{"span",span.Checked?"1":"0"},{"span_bounds",bounds.Checked?"1":"0"},{"fov",V(fov.Number)},{"distance",V(distance.Number)},{"height",V(height.Number)}};
   var names=selection();for(int i=0;i<3;++i)values[keys[i]]=names[i]??"";
   Core.WriteIni(Core.Config(root,"display.ini"),"display",values);Status("Screen & camera settings saved.","화면·카메라 설정을 저장했습니다.");
  });
 }
 sealed class MonitorChoice{public string Device{get;private set;}public string Label{get;private set;}public MonitorChoice(string device,string label){Device=device;Label=label;}}
 void SubtitlesTab(){
  var p=Tab("Subtitles","자막");
  var translation=new CheckBox{Name="koreanTranslation",Checked=state.campaign,AutoSize=true};ui.Bind(translation,"Korean campaign translation (optional; off by default)","캠페인 한국어 번역 (선택 사항·기본 꺼짐)");Row(p,translation);
  Paragraph(p,"Only reviewed campaign dialogue is translated, using the installed game's current string table. Menus, equipment, skins and new/changed text retain their current game values. Unknown game data uses original subtitles until supported. Launch through this launcher so the archive is checked before each game start.\nMouse flight and screen features work independently. Applying this selection opens Setup with your other modules retained. Close the game first.","현재 게임의 문자열 표를 기준으로 확인된 캠페인 대사만 번역합니다. 메뉴·장비·스킨과 새로 추가되거나 변경된 문구는 게임 원본을 유지합니다. 확인되지 않은 게임 데이터는 지원 전까지 원본 자막을 사용합니다. 실행 전 검사를 위해 게임은 이 런처에서 실행하세요.\n마우스 조종·화면 기능은 독립적으로 작동합니다. 적용을 누르면 다른 기능 선택을 유지한 설치 창이 열립니다. 먼저 게임을 종료하세요.");
  if(!String.IsNullOrEmpty(state.campaignStatus))Paragraph(p,"Translation check: "+state.campaignStatus,"번역 검사: "+state.campaignStatus);
  Button(Actions(p),"applyKoreanTranslation","Apply translation selection…","번역 선택 적용…",()=>OpenModuleSetup(translation.Checked));
  if(!state.mouse&&!state.display&&!state.campaign){Paragraph(p,"Subtitle positioning requires an installed module. Add one in Installation.","자막 위치를 조절하려면 모듈이 필요합니다. 설치 탭에서 추가하세요.");return;}
  var d=Core.ReadIni(Core.Config(root,"subtitle.ini"),"subtitles");string saved;int selected=d.TryGetValue("position",out saved)&&String.Equals(saved,"bottom",StringComparison.OrdinalIgnoreCase)?1:0;
  var row=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,RowCount=1,Margin=new Padding(0,3,0,8)};row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  var label=new Label{Name="subtitlePositionLabel",AutoSize=true,Dock=DockStyle.Top,Margin=new Padding(0,6,10,0)};ui.Bind(label,"Dialogue subtitle position","대사 자막 위치");row.Controls.Add(label,0,0);
  var position=new ComboBox{Name="subtitlePosition",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top,Margin=new Padding(0,2,0,0)};position.Items.AddRange(new object[]{"Original position","Bottom of screen"});position.SelectedIndex=selected;row.Controls.Add(position,1,0);Row(p,row);row.MinimumSize=new Size(0,position.PreferredHeight+position.Margin.Vertical);
  ui.OnChange(()=>{int current=position.SelectedIndex;position.Items.Clear();position.Items.AddRange(ui.Language=="ko"?new object[]{"원래 위치","화면 하단"}:new object[]{"Original position","Bottom of screen"});position.SelectedIndex=current;});
  Paragraph(p,"Choose the original position or lower supported dialogue subtitles toward the bottom.\nSaved changes apply automatically while playing.","지원하는 대사 자막을 원래 위치에 두거나 화면 하단으로 내릴 수 있습니다.\n저장하면 게임 중에도 자동으로 적용됩니다.");
  Button(Actions(p),"saveSubtitles","Save subtitle position","자막 위치 저장",()=>{Core.WriteIni(Core.Config(root,"subtitle.ini"),"subtitles",new Dictionary<string,string>{{"position",position.SelectedIndex==1?"bottom":"native"}});Status("Subtitle position saved; changes apply automatically in the game.","자막 위치를 저장했습니다. 게임 중 자동으로 적용됩니다.");});
 }
 string FgBool(string value){return value=="1"?ui.T("Yes","예"):value=="0"?ui.T("No","아니요"):ui.T("Unknown","미확인");}
 string FgMode(string value){
  var names=new Dictionary<string,string[]>{{"off",new[]{"Off","끄기"}},{"auto",new[]{"Auto","자동"}},{"2x",new[]{"2×","2배"}},{"3x",new[]{"3×","3배"}},{"4x",new[]{"4×","4배"}},{"dlaa",new[]{"DLAA","DLAA"}},{"quality",new[]{"Quality","품질"}},{"balanced",new[]{"Balanced","균형"}},{"performance",new[]{"Performance","성능"}},{"ultra_performance",new[]{"Ultra performance","최고 성능"}},{"ultra_quality",new[]{"Ultra quality","최고 품질"}}};
  string[] name;return names.TryGetValue(value??"unknown",out name)?ui.T(name[0],name[1]):ui.T("Unknown","미확인");
 }
 string FrameGenerationEvidence(){
  try{
   if(!Core.Running(root))return ui.T("Runtime status appears after starting the game.","게임을 시작하면 실행 상태를 확인할 수 있습니다.");
   var d=Core.ReadUpscalerStatus(root);if(d.Count==0)return ui.T("Waiting for a current native status sample.","현재 게임의 상태 자료를 기다리고 있습니다.");
   Func<string,string> get=key=>d.ContainsKey(key)?d[key]:"unknown";
   string text=ui.T("FG supported in this session: ","현재 실행에서 FG 지원: ")+FgBool(get("fg_supported"))+"\n"+
    ui.T("FG library mode: ","FG 라이브러리 설정 모드: ")+FgMode(get("fg_mode"))+"\n"+
    ui.T("DLSS library enable flag: ","DLSS 라이브러리 사용 표시: ")+FgBool(get("dlss_enabled"))+" · "+
    ui.T("Reported DLSS mode (legacy): ","보고된 DLSS 모드 (참고): ")+FgMode(get("dlss_mode"));
   if(d.ContainsKey("fg_actual_frames"))text+="\n"+ui.T("Last native presentation: ","마지막 네이티브 화면 제시: ")+d["fg_actual_frames"]+
    ui.T(" total frames, ","개 프레임, ")+(Int32.Parse(d["fg_actual_frames"])-1)+ui.T(" generated · estimated shown FPS: ","개 생성 · 표시 FPS 추정: ")+d["fg_frame_rate"];
   else text+="\n"+ui.T("Generated-frame evidence: unknown.","생성 프레임 증거: 미확인.");
   return text+"\n"+ui.T("Current GPU activity is unverified. The last presentation can remain cached while paused.","현재 GPU 처리 여부는 미확인입니다. 일시 정지 중에는 마지막 화면 제시 자료가 남아 있을 수 있습니다.");
  }catch{return ui.T("Runtime status is unavailable.","실행 상태를 읽을 수 없습니다.");}
 }
 void FrameGenerationTab(){
  var p=Tab("Frame generation","프레임 생성");
  Paragraph(p,"Use the game's bundled NVIDIA DLSS Frame Generation. Requires a supported RTX 40/50 series GPU and Windows hardware-accelerated GPU scheduling.\nClose the game before saving; restart it to apply changes.","게임에 포함된 NVIDIA DLSS 프레임 생성을 사용합니다. 지원되는 RTX 40·50 시리즈 GPU와 Windows 하드웨어 가속 GPU 일정 예약이 필요합니다.\n게임을 종료한 뒤 저장하세요. 변경 내용은 게임을 다시 시작하면 적용됩니다.");
  bool? requested=null;string readError=null;try{requested=Core.FrameGenerationRequested(root);}catch(Exception ex){readError=ex.Message;}
  var choice=new ComboBox{Name="frameGenerationChoice",DropDownStyle=ComboBoxStyle.DropDownList,Width=280,Margin=new Padding(0,4,0,12)};choice.Items.AddRange(new object[]{"On","Off"});choice.SelectedIndex=requested==true?0:1;Row(p,choice);
  ui.OnChange(()=>{int selected=choice.SelectedIndex;choice.Items.Clear();choice.Items.AddRange(ui.Language=="ko"?new object[]{"켜기","끄기"}:new object[]{"On","Off"});choice.SelectedIndex=selected;});
  var configured=Paragraph(p,"","");configured.Name="frameGenerationRequested";
  ui.Bind(configured,()=>{
   if(readError!=null)return ui.T("Existing settings need review; no changes have been made.","기존 설정을 확인해야 합니다. 변경된 내용은 없습니다.");
   bool managed=state.frameGeneration!=null;
   return managed?ui.T("Saved request: ","저장된 요청: ")+FgMode(state.frameGeneration.enabled?"2x":"off")+(state.suspended?ui.T(" (pack disabled; original settings restored)"," (모드 중지 중 · 원래 설정 복원됨)"):ui.T(" (applies at the next game start)"," (다음 게임 시작 시 적용)")):
    ui.T("Original settings are in use. ","원래 설정을 사용 중입니다. ")+(requested.HasValue?ui.T("Existing FG request: ","기존 FG 요청: ")+ui.T(requested.Value?"On":"Off",requested.Value?"켜기":"끄기"):ui.T("No FG override was found.","FG 변경 설정이 없습니다."));
  });
  var actions=Actions(p);
  var save=Button(actions,"saveFrameGeneration","Save frame generation","프레임 생성 저장",()=>{Core.SetFrameGeneration(root,choice.SelectedIndex==0);readError=null;state=Core.ReadState(root);Status("Frame generation request saved. Restart the game to apply it.","프레임 생성 요청을 저장했습니다. 게임을 다시 시작하면 적용됩니다.");RefreshMode();});
  var restore=Button(actions,"restoreFrameGeneration","Restore original setting","원래 설정 복원",()=>{Core.RestoreFrameGeneration(root);readError=null;state=Core.ReadState(root);requested=Core.FrameGenerationRequested(root);choice.SelectedIndex=requested==true?0:1;Status("Original frame generation settings restored. Restart the game to apply them.","원래 프레임 생성 설정을 복원했습니다. 게임을 다시 시작하면 적용됩니다.");RefreshMode();});
  Action availability=()=>{bool running=Core.Running(root);save.Enabled=!state.suspended&&!running&&readError==null;restore.Enabled=state.frameGeneration!=null&&!running&&readError==null;};ui.OnChange(availability);
  Paragraph(p,"Saving creates a managed override while preserving your other settings. Engine.ini is protected while the override is in use so the game cannot remove it. Restore returns its original settings and protection.\nDLSS upscaling, anti-aliasing and other graphics choices remain in the game's own menu.","저장하면 다른 설정을 보존하면서 관리되는 변경 값을 적용합니다. 사용 중에는 게임이 Engine.ini를 지우지 않도록 보호합니다. 복원하면 원래 설정과 보호 속성으로 돌아갑니다.\nDLSS 업스케일링·안티앨리어싱과 다른 그래픽 옵션은 게임 안의 설정에서 변경하세요.");
  var evidence=Paragraph(p,"","");evidence.Name="frameGenerationEvidence";ui.Bind(evidence,()=>FrameGenerationEvidence());
  fgStatusTimer=new System.Windows.Forms.Timer{Interval=2000};fgStatusTimer.Tick+=(s,e)=>{if(IsDisposed)return;availability();evidence.Text=FrameGenerationEvidence();};fgStatusTimer.Start();
 }
 void Manage(){
  var p=Tab("Installation","설치");Paragraph(p,"Add, remove or update the three modules with the installer.\nClose the game before changing installed modules.","설치 프로그램에서 각 기능을 추가·제거하거나 업데이트할 수 있습니다.\n설치 구성을 바꾸기 전에 게임을 종료하세요.");
  var compatibility=Paragraph(p,"","");compatibility.Name="campaignLoaderCompatibility";
  ui.Bind(compatibility,()=>{bool foreign=Core.InspectCampaignLoader(root).ForeignLoader;compatibility.Visible=foreign;return foreign?ui.T("Another mod uses Game/Binaries/Win64/dinput8.dll.\nTo keep it, install Mouse flight or Screen & camera with Korean campaign subtitles off.\nAfter removing the other loader, add Korean campaign subtitles in Installation.\nUsing these mods together in game has not been verified.","다른 모드가 Game/Binaries/Win64/dinput8.dll을 사용하고 있습니다.\n이 파일을 보존하려면 한국어 캠페인 자막을 끄고 마우스 조종·화면 기능을 설치하세요.\n기존 로더를 제거한 뒤 설치 탭에서 한국어 캠페인 자막을 추가할 수 있습니다.\n실제 게임에서 모드를 함께 사용하는 동작은 아직 검증되지 않았습니다."):"";});
  var hotasCompatibility=Paragraph(p,"","");hotasCompatibility.Name="hotasCompatibility";
  ui.Bind(hotasCompatibility,()=>{bool present;try{present=Core.InspectHotas(root).Present;}catch{hotasCompatibility.Visible=true;return ui.T("HOTAS compatibility could not be read. Create a support report before changing modules.","HOTAS 호환 상태를 읽지 못했습니다. 설치 구성을 바꾸기 전에 문제 보고서를 만들어 주세요.");}hotasCompatibility.Visible=present;return ui.T("AC8HOTAS / AnalogueYaw: use these with Mouse flight OFF. Screen and subtitles can stay enabled. If the shared UE4SS was replaced by the recognized HOTAS0.2.0 bundle, rerun Setup to merge the runtime; HOTAS folders and bindings are retained. Do not copy the full HOTAS runtime over this pack again. Combined in-game operation remains unverified.","AC8HOTAS / AnalogueYaw는 마우스 비행 조종을 끈 상태로 사용하세요. 화면과 자막 기능은 켜둘 수 있습니다. 확인된 HOTAS0.2.0 묶음으로 공용 UE4SS가 교체됐다면 Setup을 다시 실행해 통합하세요. HOTAS 폴더와 바인딩은 보존합니다. 통합 후에는 HOTAS의 공용 런타임을 다시 덮어쓰지 마세요. 실제 게임 병용은 아직 검증하지 못했습니다.");});
  var actions=Actions(p);
  Button(actions,"changeModules","Change installed modules","설치된 기능 변경",()=>OpenModuleSetup(null));
  Button(actions,"openFolder","Open game folder","게임 폴더 열기",()=>Process.Start("explorer.exe",root));
  var docs=Actions(p);Button(docs,"openReadme","Open README","사용 안내 열기",()=>Process.Start(new ProcessStartInfo(Core.Safe(root,Core.Folder+"/README_"+(ui.Language=="ko"?"KOR":"ENG")+".txt")){UseShellExecute=true}));
  Button(docs,"openLicenses","Licenses & credits","라이선스·제작 정보",()=>Process.Start("explorer.exe",Core.Safe(root,Core.Folder+"/Licenses")));
  Paragraph(p,"Original-file backups are kept outside the game folder.\nThe installer preserves saves and files belonging to other mods.","설치 전 원본 파일은 게임 폴더 밖에 보관됩니다.\n설치 프로그램은 세이브와 다른 모드의 파일을 보존합니다.");
 }
 void SupportTab(){
  var p=Tab("Support","문제 보고");
  Paragraph(p,"Create one text file with your monitor layout, selected modules, settings and recent logs. It stays on this PC until you choose to share it.","모니터 배치·설치된 기능·설정·최근 로그를 텍스트 파일 하나로 모읍니다. 직접 보내기 전에는 이 PC에만 저장됩니다.");
  Paragraph(p,"For mouse steering problems: start input recording just before reproducing the issue. It records up to two minutes of flight at four samples per second, then stops automatically. Start the game within ten minutes if it is closed. Normal play does not run this recording.","마우스 조종 문제라면 증상 재현 직전에 입력 기록을 시작하세요. 비행 중 초당 4회, 최대 2분만 기록하고 자동으로 멈춥니다. 게임이 꺼져 있다면 10분 안에 시작하세요. 평소에는 이 기록을 실행하지 않습니다.");
  var actions=Actions(p);
  var capture=Button(actions,"recordSupportInput","Start input recording","입력 기록 시작",()=>{
   if(!state.mouse)throw new Exception(ui.T("Mouse flight is not installed.","마우스 조종이 설치되지 않았습니다."));
   long token=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds;
   Core.WriteIni(Core.Config(root,"config.ini"),"diagnostics",new Dictionary<string,string>{{"support_token",token.ToString(CultureInfo.InvariantCulture)}});
   Status("Input recording armed. Reproduce the issue, close the game, then create a report.","입력 기록을 준비했습니다. 문제를 재현하고 게임을 종료한 뒤 보고서를 만드세요.");
  });capture.Enabled=state.mouse;
  Button(actions,"stopSupportInput","Stop input recording","입력 기록 중지",()=>{Core.WriteIni(Core.Config(root,"config.ini"),"diagnostics",new Dictionary<string,string>{{"support_token","0"}});Status("Input recording stopped; existing logs are retained.","입력 기록을 중지했습니다. 기존 로그는 유지합니다.");});
  Paragraph(p,"After reproducing the issue, close the game and create a report so its logs are saved. Share BugReport_*.txt together with the mission, camera mode, issue time and what you were doing. A short video also helps with steering or display problems.","증상 재현 후 게임을 종료하고 보고서를 만들어야 로그가 모두 저장됩니다. BugReport_*.txt와 함께 미션·시점·발생 시각·당시 조작을 알려주세요. 조종이나 화면 문제라면 짧은 영상도 도움이 됩니다.");
  var export=Button(Actions(p),"createSupportReport","Create bug report","버그 보고서 만들기",()=>{});
  export.Click+=async(s,e)=>{
   if(!export.Enabled)return;export.Enabled=false;string language=ui.Language;
   try{
    Status("Collecting recent logs…","최근 로그를 모으고 있습니다…");
    string path=await System.Threading.Tasks.Task.Run(()=>SupportReport.Create(root,language));
    if(IsDisposed)return;
    Status("Report saved. Review the text before sharing it.","보고서를 저장했습니다. 보내기 전에 내용을 확인하세요.");
    Process.Start("explorer.exe","/select,\""+path+"\"");
   }catch(Exception ex){if(!IsDisposed)Dialog(ui.Error(ex),MessageBoxIcon.Error);}
   finally{if(!IsDisposed)export.Enabled=true;}
  };
 }
 void OpenModuleSetup(bool? campaign){
  if(Core.Running(root))throw new Exception("Close ACE COMBAT 8 first.");
  // The installer skips identical owned bytes, including its own executable.
  // Reuse that verified file rather than creating another executable in Temp.
  string setup=Core.Safe(root,Core.Folder+"/Setup.exe");
  var installed=Core.ReadState(root);var item=installed==null?null:installed.files.FirstOrDefault(x=>x.path==Core.Folder+"/Setup.exe");
  if(item==null||!File.Exists(setup)||Core.HashFile(setup)!=item.hash)throw new Exception("Installation verification failed: "+Core.Folder+"/Setup.exe");
  string args="--ui-root \""+root+"\""+(campaign.HasValue?" "+(campaign.Value?"1":"0"):"");
  Process.Start(new ProcessStartInfo(setup,args){WorkingDirectory=root,UseShellExecute=true});Close();
 }
 protected override void Dispose(bool disposing){if(disposing){if(fgStatusTimer!=null)fgStatusTimer.Dispose();help.Dispose();}base.Dispose(disposing);}
 protected override void WndProc(ref Message m){base.WndProc(ref m);if(m.Msg==0x02E0&&IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>UiWindow.Fit(this)));}
}

// Physical desktop discovery is shared by the launcher explanation and support
// reports. Selection deliberately mirrors ac8display::choose_span.
internal static class DisplayTopology {
 internal sealed class Monitor {
  internal Rectangle Bounds;internal bool Primary;internal string Device;
  internal Monitor(Rectangle bounds,bool primary,string device){Bounds=bounds;Primary=primary;Device=device;}
 }
 internal sealed class Layout {
  internal Monitor[] Monitors=new Monitor[0];internal Rectangle SpanBounds;
  internal bool CanSpan;internal string Reason="no_primary_monitor";
  internal string SelectionDetails="";internal long LeftGap,RightGap,LeftTop,LeftBottom,RightTop,RightBottom;
 }
 internal static Layout Select(Monitor[] monitors,string[] selection=null,bool allowBounds=false){
  var result=new Layout{Monitors=monitors??new Monitor[0]};var all=result.Monitors;
  if(selection!=null&&selection.Any(x=>!String.IsNullOrEmpty(x))){
   if(selection.Length!=3||selection.Any(String.IsNullOrEmpty)){result.Reason="selected_monitor_missing";return result;}
   var chosen=new Monitor[3];
   for(int role=0;role<3;++role){var matches=all.Where(x=>String.Equals(x.Device,selection[role],StringComparison.OrdinalIgnoreCase)).ToArray();if(matches.Length!=1){result.Reason=matches.Length==0?"selected_monitor_missing":"selected_monitor_ambiguous";return result;}chosen[role]=matches[0];}
   if(Object.ReferenceEquals(chosen[0],chosen[1])||Object.ReferenceEquals(chosen[0],chosen[2])||Object.ReferenceEquals(chosen[1],chosen[2])){result.Reason="selected_monitor_duplicate";return result;}
   var l=chosen[0].Bounds;var c=chosen[1].Bounds;var r=chosen[2].Bounds;long w=c.Width,h=c.Height;
   result.SelectionDetails="L "+l.X+","+l.Y+" "+l.Width+"x"+l.Height+"; C "+c.X+","+c.Y+" "+c.Width+"x"+c.Height+"; R "+r.X+","+r.Y+" "+r.Width+"x"+r.Height;
   result.LeftGap=(long)c.Left-l.Right;result.RightGap=(long)r.Left-c.Right;result.LeftTop=(long)l.Top-c.Top;result.LeftBottom=(long)l.Bottom-c.Bottom;result.RightTop=(long)r.Top-c.Top;result.RightBottom=(long)r.Bottom-c.Bottom;
   if(allowBounds){
    long x=chosen.Min(m=>(long)m.Bounds.Left),y=chosen.Min(m=>(long)m.Bounds.Top),right=chosen.Max(m=>(long)m.Bounds.Right),bottom=chosen.Max(m=>(long)m.Bounds.Bottom);
    if(chosen.Any(m=>m.Bounds.Width<=0||m.Bounds.Height<=0)||right-x<=0||bottom-y<=0||right-x>16384||bottom-y>16384){result.Reason="invalid_monitor_dimensions";return result;}
    bool aligned=l.Width==w&&r.Width==w&&l.Top==c.Top&&r.Top==c.Top&&l.Bottom==c.Bottom&&r.Bottom==c.Bottom&&l.Right==c.Left&&c.Right==r.Left;
    result.SpanBounds=new Rectangle((int)x,(int)y,(int)(right-x),(int)(bottom-y));result.CanSpan=true;result.Reason=aligned?"ok":"selected_bounds";return result;
   }
   if(w<=0||h<=0||w*3>16384||h>16384){result.Reason="invalid_monitor_dimensions";return result;}
   if(l.Width!=w||r.Width!=w||l.Top!=c.Top||r.Top!=c.Top||l.Bottom!=c.Bottom||r.Bottom!=c.Bottom||l.Right!=c.Left||c.Right!=r.Left){result.Reason="selected_monitors_not_aligned";return result;}
   result.SpanBounds=new Rectangle(l.Left,c.Top,(int)(w*3),(int)h);result.CanSpan=true;result.Reason="ok";return result;
  }
  var primaries=all.Where(x=>x.Primary).ToArray();
  if(primaries.Length!=1){result.Reason=primaries.Length==0?"no_primary_monitor":"multiple_primary_monitors";return result;}
  var primary=primaries[0];long width=primary.Bounds.Width,height=primary.Bounds.Height;
  if(width<=0||height<=0||width*3>16384||height>16384){result.Reason="invalid_monitor_dimensions";return result;}
  for(int i=0;i<all.Length;++i)for(int j=i+1;j<all.Length;++j)if(all[i].Bounds==all[j].Bounds){result.Reason="duplicate_monitor_bounds";return result;}
  Rectangle selected=Rectangle.Empty;int candidates=0;
  foreach(var center in all){
   var c=center.Bounds;if(c.Width!=width||c.Height!=height)continue;
   Monitor left=null,right=null;
   foreach(var monitor in all){
    if(Object.ReferenceEquals(monitor,center))continue;var r=monitor.Bounds;
    if(r.Width!=width||r.Top!=c.Top||r.Bottom!=c.Bottom)continue;
    if(r.Right==c.Left)left=monitor;if(r.Left==c.Right)right=monitor;
   }
   if(left==null||right==null||(!Object.ReferenceEquals(primary,left)&&!Object.ReferenceEquals(primary,center)&&!Object.ReferenceEquals(primary,right)))continue;
   var next=new Rectangle(left.Bounds.Left,c.Top,(int)(width*3),(int)height);
   if(Object.ReferenceEquals(primary,center)){result.SpanBounds=next;result.CanSpan=true;result.Reason="ok";return result;}
   selected=next;++candidates;
  }
  if(candidates==1){result.SpanBounds=selected;result.CanSpan=true;result.Reason="ok";}else result.Reason=candidates>1?"ambiguous_span_layout":"three_aligned_adjacent_monitors_required";
  return result;
 }
 [StructLayout(LayoutKind.Sequential)] struct NativeRect{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct MonitorInfo{public int Size;public NativeRect Bounds,Work;public uint Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Device;}
 delegate bool MonitorCallback(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data);
 [DllImport("user32.dll",SetLastError=true)]static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr rect,MonitorCallback callback,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true,EntryPoint="GetMonitorInfoW")]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 internal static Layout ReadPhysical(params string[] selection){
  IntPtr old=IntPtr.Zero;var monitors=new List<Monitor>();
  try{
   old=SetThreadDpiAwarenessContext(new IntPtr(-4));if(old==IntPtr.Zero)return new Layout{Reason="physical_dpi_context_unavailable"};
   bool failed=false;
   MonitorCallback callback=(monitor,dc,rect,data)=>{var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};if(!GetMonitorInfo(monitor,ref info)){failed=true;return false;}var r=info.Bounds;monitors.Add(new Monitor(new Rectangle(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top),(info.Flags&1)!=0,info.Device));return true;};
   if(!EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,callback,IntPtr.Zero)||failed)return new Layout{Monitors=monitors.ToArray(),Reason="monitor_enumeration_failed"};
   return Select(monitors.ToArray(),selection);
  }catch{return new Layout{Monitors=monitors.ToArray(),Reason="monitor_enumeration_failed"};}
  finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
 }
}

internal sealed class MonitorLayoutDiagram : Control {
 internal DisplayTopology.Monitor[] Monitors=new DisplayTopology.Monitor[0];
 internal string[] Selection=new string[3];internal bool Korean;internal Rectangle? GameBounds;
 internal MonitorLayoutDiagram(){Name="monitorLayoutDiagram";DoubleBuffered=true;Height=205;MinimumSize=new Size(100,170);Dock=DockStyle.Top;Margin=new Padding(0,8,0,8);}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  if(Monitors.Length==0)return;var all=Monitors.Select(x=>x.Bounds).Aggregate(Rectangle.Union);
  if(all.Width<=0||all.Height<=0)return;float scale=Math.Min((ClientSize.Width-30f)/all.Width,(ClientSize.Height-26f)/all.Height);if(scale<=0)return;
  float ox=(ClientSize.Width-all.Width*scale)/2f,oy=(ClientSize.Height-all.Height*scale)/2f;
  for(int i=0;i<Monitors.Length;++i){var m=Monitors[i];var b=m.Bounds;var r=new RectangleF(ox+(b.X-all.X)*scale,oy+(b.Y-all.Y)*scale,b.Width*scale,b.Height*scale);
   int role=Array.FindIndex(Selection,x=>!String.IsNullOrEmpty(x)&&String.Equals(x,m.Device,StringComparison.OrdinalIgnoreCase));
   using(var fill=new SolidBrush(role>=0?Color.FromArgb(36,94,132):Color.FromArgb(38,44,54)))g.FillRectangle(fill,r);
   using(var edge=new Pen(role>=0?Color.DeepSkyBlue:Color.SlateGray,role==1?3:1))g.DrawRectangle(edge,r.X,r.Y,r.Width,r.Height);
   string name="#"+(i+1)+"  "+b.Width+" × "+b.Height+(m.Primary?(Korean?"\nWindows 주 모니터":"\nWindows main display"):"");
   if(role>=0)name+="\n"+(Korean?new[]{"게임 왼쪽","게임 가운데","게임 오른쪽"}[role]:new[]{"Game left","Game center","Game right"}[role]);
   using(var brush=new SolidBrush(Color.White))using(var font=new Font("Segoe UI",Math.Max(6,Math.Min(10,r.Width/16f))))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString(name,font,brush,r,format);
  }
  if(GameBounds.HasValue){var b=GameBounds.Value;using(var edge=new Pen(Color.Gold,2)){edge.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;g.DrawRectangle(edge,ox+(b.X-all.X)*scale,oy+(b.Y-all.Y)*scale,b.Width*scale,b.Height*scale);}}
 }
}

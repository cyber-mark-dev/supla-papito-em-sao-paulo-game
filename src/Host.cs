using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SuplaSP
{
    // Native window owns input and clocks; simulation remains independent.
    public sealed class GameWindow : Form
    {
        private readonly SaveStore store;
        public readonly GameModel Model;
        private readonly GameRenderer renderer;
        private readonly AudioEngine audio;
        private readonly System.Windows.Forms.Timer timer;
        private readonly Stopwatch clock=new Stopwatch();
        private readonly HashSet<Keys> held=new HashSet<Keys>();
        private readonly InputState input=new InputState();
        private readonly Bitmap frame=new Bitmap(640,400);
        private readonly Graphics canvas;
        private double previous;
        private float accumulator,uiTime;
        private bool firing;
        private Point mouseClient=new Point(320,220);
        private GameState settingsReturn=GameState.Title,bestiaryReturn=GameState.Title,lastState=GameState.Title;
        private string saveWarning="";
        private float warningTime;
        private bool fullscreen;
        private Rectangle previousBounds;
        private FormWindowState previousWindowState;
        public GameWindow() : this(null,AppDomain.CurrentDomain.BaseDirectory) { }
        public GameWindow(string saveDirectory) : this(saveDirectory,AppDomain.CurrentDomain.BaseDirectory) { }
        public GameWindow(string saveDirectory,string gameRoot)
        {
            Text="SUPLA: PAPITO EM SAO PAULO | C'MON KIDS! | V4.2";
            StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;BackColor=Color.Black;
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;MinimizeBox=true;
            MinimumSize=SizeFromClientSize(new Size(640,400));
            Rectangle screen=Screen.PrimaryScreen.WorkingArea;
            float scale=Math.Max(1,Math.Min(2,Math.Min((screen.Width-32)/640f,(screen.Height-64)/400f)));
            ClientSize=new Size((int)(640*scale),(int)(400*scale));
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            store=new SaveStore(saveDirectory);SaveData data=store.Load();
            Model=new GameModel(data);Model.Persist=Persist;
            renderer=new GameRenderer();
            string root=String.IsNullOrEmpty(gameRoot)?AppDomain.CurrentDomain.BaseDirectory:gameRoot;
            audio=new AudioEngine(root);canvas=Graphics.FromImage(frame);
            if(store.LastError.Length>0){saveWarning=store.LastError;warningTime=15;}
            timer=new System.Windows.Forms.Timer();timer.Interval=8;timer.Tick+=Tick;
            KeyDown+=Down;KeyUp+=Up;MouseMove+=MouseMotion;MouseDown+=MousePress;MouseUp+=MouseRelease;MouseWheel+=Wheel;
            Deactivate+=WindowDeactivated;FormClosing+=ClosingGame;Resize+=WindowResized;
            clock.Start();previous=clock.Elapsed.TotalSeconds;timer.Start();
        }
        private void Persist(SaveData data)
        {if(!store.Save(data)){saveWarning=store.LastError;warningTime=15;}}
        private bool Pressed(Keys k){return held.Contains(k);}
        private void ClearInput(){held.Clear();firing=false;input.Firing=false;input.InteractHeld=false;input.MoveX=input.MoveY=0;}
        private void RefreshAim()
        {
            Rectangle v=Viewport();
            float sx=(mouseClient.X-v.X)*640f/v.Width,sy=(mouseClient.Y-v.Y)*400f/v.Height;
            PointF point=renderer.ScreenToWorld(sx,sy);
            input.AimX=point.X;input.AimY=point.Y;
        }
        private void Tick(object sender,EventArgs args)
        {
            double now=clock.Elapsed.TotalSeconds;float elapsed=(float)Math.Min(.1,Math.Max(0,now-previous));previous=now;
            uiTime+=elapsed;warningTime=Math.Max(0,warningTime-elapsed);
            if(WindowState==FormWindowState.Minimized){ClearInput();if(Model.State==GameState.Playing)Model.TogglePause();}
            if(Model.State!=lastState){ClearInput();lastState=Model.State;accumulator=0;}
            RefreshAim(); // A stationary pointer follows camera movement too.
            input.MoveX=(Pressed(Keys.D)||Pressed(Keys.Right)?1:0)-(Pressed(Keys.A)||Pressed(Keys.Left)?1:0);
            input.MoveY=(Pressed(Keys.S)||Pressed(Keys.Down)?1:0)-(Pressed(Keys.W)||Pressed(Keys.Up)?1:0);
            input.Firing=firing&&Model.State==GameState.Playing;
            input.InteractHeld=(Pressed(Keys.F)||Pressed(Keys.E))&&Model.State==GameState.Playing;
            accumulator+=elapsed;const float step=1f/60f;int updates=0;
            while(accumulator>=step&&updates<6){Model.Update(step,input);accumulator-=step;updates++;}
            if(updates==6&&accumulator>=step)accumulator=0;
            audio.Enabled=Model.Save.Sound;audio.Music=Model.Save.Music&&!Model.RhythmMode;
            audio.MusicVolume=Model.Save.MusicVolume;audio.SfxVolume=Model.Save.SfxVolume;
            bool boss=false;foreach(Enemy e in Model.Enemies)if(e.Kind>=3){boss=true;break;}
            audio.SetScene(Model.Stage,boss);
            foreach(string cue in Model.Sounds)audio.Play(cue);Model.Sounds.Clear();
            bool audible=WindowState!=FormWindowState.Minimized&&Model.State!=GameState.Pause&&Model.State!=GameState.Journal&&Model.State!=GameState.Bestiary;
            audio.Update(elapsed,audible);
            if(WindowState!=FormWindowState.Minimized)Invalidate();
        }
        // Fit keeps the complete canvas visible at any client size, including maximize.
        public Rectangle Viewport()
        {
            double scale=Math.Min(Math.Max(1,ClientSize.Width)/640.0,Math.Max(1,ClientSize.Height)/400.0);
            int w=Math.Max(1,(int)Math.Floor(640*scale)),h=Math.Max(1,(int)Math.Floor(400*scale));
            return new Rectangle((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(renderer==null)return;
            renderer.Render(canvas,Model,uiTime);
            e.Graphics.Clear(Color.Black);Rectangle v=Viewport();
            e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
            int sx=0,sy=0;
            if(Model.Save.Shake&&!Model.Save.ReducedMotion&&Model.State==GameState.Playing&&Model.Shake>0)
            {sx=(int)(Math.Sin(uiTime*131)*Math.Min(3,Model.Shake*.3f));sy=(int)(Math.Cos(uiTime*103)*Math.Min(3,Model.Shake*.3f));}
            e.Graphics.DrawImage(frame,new Rectangle(v.X+sx,v.Y+sy,v.Width,v.Height),0,0,640,400,GraphicsUnit.Pixel);
            if(warningTime>0&&saveWarning.Length>0)
            {
                using(SolidBrush b=new SolidBrush(Color.FromArgb(240,25,20,20)))e.Graphics.FillRectangle(b,4,Math.Max(0,ClientSize.Height-54),Math.Max(1,ClientSize.Width-8),50);
                e.Graphics.DrawString("Aviso de progresso: "+saveWarning,SystemFonts.MessageBoxFont,Brushes.Orange,new RectangleF(10,Math.Max(0,ClientSize.Height-50),Math.Max(1,ClientSize.Width-20),44));
            }
        }
        private void Down(object sender,KeyEventArgs e)
        {
            e.SuppressKeyPress=true;
            if(e.Alt&&e.KeyCode==Keys.F4){Close();return;}
            if(held.Contains(e.KeyCode))return;held.Add(e.KeyCode);
            GameState s=Model.State;
            if(e.KeyCode==Keys.M){Model.Save.Sound=!Model.Save.Sound;Persist(Model.Save);return;}
            if(e.KeyCode==Keys.F11||(e.Alt&&e.KeyCode==Keys.Enter)){ToggleFullscreen();return;}
            if(s==GameState.Cutscene)
            {if(e.KeyCode==Keys.Enter)Model.AdvanceCutscene(false);else if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Escape)Model.AdvanceCutscene(true);return;}
            if(e.KeyCode==Keys.Escape)
            {
                if(s==GameState.Playing||s==GameState.Pause)Model.TogglePause();
                else if(s==GameState.Journal)Model.ToggleJournal();
                else if(s==GameState.Bestiary)Model.State=bestiaryReturn;
                else if(s==GameState.Settings){Model.State=settingsReturn;Persist(Model.Save);}
                else if(s==GameState.Title)Close();
                else if(s==GameState.Results||s==GameState.Defeat||s==GameState.Victory){renderer.SelectedStage=Model.Stage;Model.State=GameState.Select;}
                else Model.Menu();ClearInput();return;
            }
            if(s==GameState.Playing)
            {
                if(e.KeyCode==Keys.P)Model.TogglePause();
                else if(e.KeyCode==Keys.J||e.KeyCode==Keys.Q)Model.ToggleJournal();
                else if(e.KeyCode==Keys.B)OpenBestiary();
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.E){if(Model.RhythmMode)Model.RhythmTap();else Model.Interact();}
                else if(e.KeyCode==Keys.Space){if(Model.RhythmMode)Model.RhythmTap();else Model.Dash(input.MoveX,input.MoveY);}
                else if(e.KeyCode==Keys.G)Model.DropCargo();
                else if(e.KeyCode==Keys.R)Model.Pulse();return;
            }
            if(s==GameState.Pause)
            {
                if(e.KeyCode==Keys.P||e.KeyCode==Keys.Enter)Model.TogglePause();
                else if(e.KeyCode==Keys.J||e.KeyCode==Keys.Q)Model.ToggleJournal();
                else if(e.KeyCode==Keys.B)OpenBestiary();
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.O)OpenSettings();
                else if(e.KeyCode==Keys.Back){renderer.SelectedStage=Model.Stage;Model.State=GameState.Select;}return;
            }
            if(s==GameState.Journal)
            {
                if(e.KeyCode==Keys.J||e.KeyCode==Keys.Q||e.KeyCode==Keys.Enter)Model.ToggleJournal();
                else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.PageDown)renderer.JournalScroll++;
                else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.PageUp)renderer.JournalScroll=Math.Max(0,renderer.JournalScroll-1);return;
            }
            if(s==GameState.Bestiary)
            {
                if(e.KeyCode==Keys.B||e.KeyCode==Keys.Enter)Model.State=bestiaryReturn;
                else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Right)renderer.JournalScroll=(renderer.JournalScroll+1)%6;
                else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Left)renderer.JournalScroll=(renderer.JournalScroll+5)%6;return;
            }
            if(s==GameState.Title)
            {
                if(e.KeyCode==Keys.Enter){renderer.SelectedStage=Math.Max(0,Model.Save.Unlocked-1);Model.State=GameState.Select;}
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.O)OpenSettings();
                else if(e.KeyCode==Keys.C)Model.State=GameState.Credits;
                else if(e.KeyCode==Keys.B)OpenBestiary();else SelectNumber(e.KeyCode);
            }
            else if(s==GameState.Select)
            {
                if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Left)SelectStep(-1);
                else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Right)SelectStep(1);
                else if(e.KeyCode==Keys.Enter){ClearInput();Model.StartStage(renderer.SelectedStage);}
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.O)OpenSettings();
                else if(e.KeyCode==Keys.B)OpenBestiary();else SelectNumber(e.KeyCode);
            }
            else if(s==GameState.Results){if(e.KeyCode==Keys.Enter){ClearInput();Model.NextStage();}else if(e.KeyCode==Keys.R||e.KeyCode==Keys.T)Model.Retry();}
            else if(s==GameState.Defeat){if(e.KeyCode==Keys.R||e.KeyCode==Keys.T||e.KeyCode==Keys.Enter){ClearInput();Model.Retry();}}
            else if(s==GameState.Victory){if(e.KeyCode==Keys.Enter)Model.State=GameState.Select;}
            else if(s==GameState.Credits){if(e.KeyCode==Keys.Enter)Model.Menu();}
            else if(s==GameState.Settings)ChangeSetting(e.KeyCode);
        }
        private void SelectStep(int direction)
        {
            int n=renderer.SelectedStage;
            for(int i=0;i<9;i++){n=(n+direction+9)%9;if(n<Math.Min(8,Model.Save.Unlocked)||(n==8&&Model.Save.SecretUnlocked)){renderer.SelectedStage=n;break;}}
            Model.Cue("menu");
        }
        private void SelectNumber(Keys k)
        {
            int n=(int)k-(int)Keys.D1;
            if(n>=0&&n<9&&(n<Math.Min(8,Model.Save.Unlocked)||(n==8&&Model.Save.SecretUnlocked))){renderer.SelectedStage=n;Model.State=GameState.Select;}
        }
        private void OpenSettings(){settingsReturn=Model.State;Model.State=GameState.Settings;renderer.SettingIndex=0;ClearInput();}
        private void OpenBestiary(){bestiaryReturn=Model.State;Model.State=GameState.Bestiary;renderer.JournalScroll=0;ClearInput();}
        private void ChangeSetting(Keys k)
        {
            if(k==Keys.Up)renderer.SettingIndex=(renderer.SettingIndex+3)%4;
            else if(k==Keys.Down)renderer.SettingIndex=(renderer.SettingIndex+1)%4;
            else if(k==Keys.Left||k==Keys.Right||k==Keys.Enter||k==Keys.Space)
            {
                int i=renderer.SettingIndex;float step=k==Keys.Left?-.1f:.1f;
                if(i==0)Model.Save.Difficulty=(Model.Save.Difficulty+(k==Keys.Left?2:1))%3;
                bool toggle=k==Keys.Enter||k==Keys.Space;
                if(i==1){if(toggle)Model.Save.Music=!Model.Save.Music;else Model.Save.MusicVolume=Volume(Model.Save.MusicVolume+step);}
                if(i==2){if(toggle)Model.Save.Sound=!Model.Save.Sound;else Model.Save.SfxVolume=Volume(Model.Save.SfxVolume+step);}
                if(i==3){Model.Save.ReducedMotion=!Model.Save.ReducedMotion;Model.Save.Shake=!Model.Save.ReducedMotion;}
                Model.Cue("menu");Persist(Model.Save);
            }
        }
        private static float Volume(float value){return Math.Max(0,Math.Min(1,value));}
        private void Up(object sender,KeyEventArgs e){held.Remove(e.KeyCode);e.SuppressKeyPress=true;}
        private void MouseMotion(object sender,MouseEventArgs e){mouseClient=e.Location;RefreshAim();}
        private void MousePress(object sender,MouseEventArgs e)
        {
            MouseMotion(sender,e);Rectangle v=Viewport();float y=(e.Y-v.Y)*400f/v.Height;
            if(e.Button==MouseButtons.Left&&v.Contains(e.Location)&&y>=48&&y<360&&Model.State==GameState.Playing&&!Model.RhythmMode)firing=true;
        }
        private void MouseRelease(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)firing=false;}
        private void Wheel(object sender,MouseEventArgs e)
        {if(Model.State==GameState.Journal)renderer.JournalScroll=Math.Max(0,renderer.JournalScroll+(e.Delta<0?1:-1));}
        private void WindowDeactivated(object sender,EventArgs e){ClearInput();if(Model.State==GameState.Playing)Model.TogglePause();}
        private void WindowResized(object sender,EventArgs e)
        {if(timer==null)return;if(WindowState==FormWindowState.Minimized){WindowDeactivated(sender,e);timer.Interval=100;}else timer.Interval=8;}
        private void ClosingGame(object sender,FormClosingEventArgs e){timer.Stop();Persist(Model.Save);}
        private void ToggleFullscreen()
        {
            ClearInput();fullscreen=!fullscreen;
            if(fullscreen)
            {
                previousWindowState=WindowState;previousBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;
            }
            else {FormBorderStyle=FormBorderStyle.Sizable;WindowState=FormWindowState.Normal;Bounds=previousBounds;WindowState=previousWindowState;}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){if(timer!=null)timer.Dispose();if(audio!=null)audio.Dispose();if(renderer!=null)renderer.Dispose();if(canvas!=null)canvas.Dispose();frame.Dispose();}
            base.Dispose(disposing);
        }
    }
    public static class Launcher
    {
        public static void Run(){Run(AppDomain.CurrentDomain.BaseDirectory);}
        public static void Run(string root){using(GameWindow game=new GameWindow(null,root))game.ShowDialog();}
    }
}

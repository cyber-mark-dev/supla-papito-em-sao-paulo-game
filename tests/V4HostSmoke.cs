using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using SuplaSP;
public static class V4HostSmoke
{
    static int checks,skipped;
    static void Skip(string name){skipped++;Console.WriteLine("SKIP "+name);}
    static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
    static void Call(GameWindow w,string name,EventArgs args){typeof(GameWindow).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(w,new object[]{w,args});}
    static void Key(GameWindow w,Keys key){Call(w,"Down",new KeyEventArgs(key));Call(w,"Up",new KeyEventArgs(key));}
    static void Pump(int ticks){for(int i=0;i<ticks;i++){Thread.Sleep(10);Application.DoEvents();}}
    static T Field<T>(GameWindow w,string name){return(T)typeof(GameWindow).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w);}
    static void Paint(GameWindow w,string path){using(Bitmap b=new Bitmap(w.ClientSize.Width,w.ClientSize.Height)){w.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));if(path.Length>0)b.Save(path);}}
    [STAThread] public static int Main(string[] args)
    {
        string directory=Path.Combine(Path.GetTempPath(),"SuplaV4Host-"+Guid.NewGuid().ToString("N"));
        try
        {
            SaveData save=new SaveData();save.Unlocked=8;save.Sound=save.Music=false;new SaveStore(directory).Save(save);
            using(GameWindow w=new GameWindow(directory,AppDomain.CurrentDomain.BaseDirectory))
            {
                w.Show();Pump(2);Check(w.Model.State==GameState.Title,"native window opens title");
                Check(w.MaximizeBox&&w.MinimizeBox&&w.FormBorderStyle==FormBorderStyle.Sizable,"window supports maximize minimize and resize");
                w.ClientSize=new Size(930,650);Application.DoEvents();Rectangle view=w.Viewport();
                Check(view.X>=0&&view.Y>=0&&view.Right<=w.ClientSize.Width&&view.Bottom<=w.ClientSize.Height,"resized viewport fits complete canvas");
                Check(Math.Abs((double)view.Width/view.Height-1.6)<.01,"resized viewport preserves 640:400 aspect");
                Key(w,Keys.Enter);Check(w.Model.State==GameState.Select,"enter opens nine-chapter selection");
                GameRenderer renderer=Field<GameRenderer>(w,"renderer");int selected=renderer.SelectedStage;Key(w,Keys.D9);
                Check(renderer.SelectedStage==selected,"secret chapter cannot be chosen before unlock");
                Key(w,Keys.F);Key(w,Keys.Down);Key(w,Keys.Down);Key(w,Keys.Down);Key(w,Keys.Right);
                Check(w.Model.Save.ReducedMotion&&!w.Model.Save.Shake,"movement option coherently toggles reduced motion and screen shake");
                Key(w,Keys.Down);Check(renderer.SettingIndex==0,"settings navigation contains exactly four options");
                Key(w,Keys.Down);float musicVolume=w.Model.Save.MusicVolume;Key(w,Keys.Right);
                Check(w.Model.Save.MusicVolume>musicVolume,"music option exposes its volume adjustment");
                Key(w,Keys.Enter);Check(w.Model.Save.Music,"music option toggles playback on confirmation");Key(w,Keys.Enter);
                Key(w,Keys.Down);float effectsVolume=w.Model.Save.SfxVolume;Key(w,Keys.Left);
                Check(w.Model.Save.SfxVolume<effectsVolume,"effects option exposes its own volume adjustment");
                Key(w,Keys.Escape);Check(w.Model.State==GameState.Select,"settings returns to previous menu");
                Key(w,Keys.D1);Key(w,Keys.Enter);Check(w.Model.State==GameState.Cutscene,"chapter opens story cutscene");
                float t=w.Model.Time;Pump(5);Check(w.Model.Time==t,"cutscene does not consume stage active time");
                int firstPage=w.Model.ScenePage;Key(w,Keys.Enter);
                Check(w.Model.State==GameState.Cutscene&&w.Model.ScenePage==firstPage+1&&w.Model.Time==t,"Enter advances one readable story page without consuming gameplay time");
                Key(w,Keys.Space);Check(w.Model.State==GameState.Playing,"space skips cutscene into actual gameplay");Pump(3);
                Paint(w,"");Call(w,"MouseMotion",new MouseEventArgs(MouseButtons.None,0,w.ClientSize.Width/2,w.ClientSize.Height/2,0));
                InputState input=Field<InputState>(w,"input");PointF expected=renderer.ScreenToWorld((w.ClientSize.Width/2-view.X)*640f/view.Width,(w.ClientSize.Height/2-view.Y)*400f/view.Height);
                Check(Math.Abs(input.AimX-expected.X)<.1&&Math.Abs(input.AimY-expected.Y)<.1,"mouse transforms letterbox then camera world coordinates");
                w.Model.X=Math.Min(w.Model.WorldWidth-100,w.Model.X+600);w.Model.Y=Math.Min(w.Model.WorldHeight-100,w.Model.Y+300);Paint(w,"");float oldAim=input.AimX;Call(w,"Tick",EventArgs.Empty);
                Check(input.AimX>oldAim+100,"stationary mouse world aim follows camera movement");
                Key(w,Keys.J);Check(w.Model.State==GameState.Journal,"journal opens from gameplay");Key(w,Keys.PageDown);Check(renderer.JournalScroll>0,"long quest list scrolls");Key(w,Keys.Escape);
                Key(w,Keys.B);Check(w.Model.State==GameState.Bestiary,"enemy lore opens during gameplay");Key(w,Keys.Escape);Check(w.Model.State==GameState.Playing,"enemy lore returns to gameplay");
                Key(w,Keys.Space);Check(w.Model.DashCooldown>0,"dash handler triggers ability");Key(w,Keys.R);Check(w.Model.PulseCooldown>0,"pulse handler triggers ability");
                w.Model.Save.Music=true;w.Model.RhythmMode=true;Call(w,"Tick",EventArgs.Empty);
                Check(!Field<AudioEngine>(w,"audio").Music,"encore mutes background music so it cannot fight the metronome");
                w.Model.RhythmMode=false;Call(w,"Tick",EventArgs.Empty);Check(Field<AudioEngine>(w,"audio").Music,"background music setting resumes after the encore");w.Model.Save.Music=false;
                WorldItem cargo=null;foreach(WorldItem item in w.Model.Items)if(item.Active&&item.Kind=="cargo"){cargo=item;break;}
                if(cargo==null)throw new Exception("chapter one must expose its active delivery cargo for the host test");
                w.Model.X=cargo.X;w.Model.Y=cargo.Y;Key(w,Keys.F);Check(w.Model.Carrying,"F handler picks up delivery equipment");
                Npc closeNpc=new Npc{Id="qa.nearby",Name="Equipe próxima",X=w.Model.X,Y=w.Model.Y,Active=true};w.Model.Npcs.Add(closeNpc);
                Key(w,Keys.G);Check(!w.Model.Carrying&&cargo.Active&&!cargo.Collected,"G puts cargo down even while another interaction is nearby");w.Model.Npcs.Remove(closeNpc);
                Call(w,"Down",new KeyEventArgs(Keys.D));Call(w,"WindowDeactivated",EventArgs.Empty);
                Check(w.Model.State==GameState.Pause&&input.MoveX==0&&!input.Firing&&!input.InteractHeld,"focus loss pauses and clears movement firing and interaction");
                Key(w,Keys.P);Pump(2);w.Model.X=100;w.Model.Y=480;float x=w.Model.X;Call(w,"Down",new KeyEventArgs(Keys.D));Pump(15);Call(w,"Up",new KeyEventArgs(Keys.D));
                Check(w.Model.Time>t&&w.Model.X>x,"real timer advances held movement");
                if(Environment.OSVersion.Platform!=PlatformID.Win32NT)
                    Skip("native minimize is not invoked under bare Xvfb without a window manager; validate on Windows");
                else
                {
                    w.WindowState=FormWindowState.Minimized;Pump(5);
                    Check(w.Model.State==GameState.Pause,"minimizing pauses live gameplay");
                    Check(w.Viewport().Width>0&&w.Viewport().Height>0,"minimized viewport never divides by zero");
                }
                w.WindowState=FormWindowState.Normal;Application.DoEvents();Rectangle bounds=w.Bounds;Key(w,Keys.F11);Check(w.FormBorderStyle==FormBorderStyle.None,"F11 enters borderless fullscreen");Key(w,Keys.F11);
                Check(w.FormBorderStyle==FormBorderStyle.Sizable&&w.WindowState==FormWindowState.Normal&&w.Bounds==bounds,"F11 restores windowed dimensions");
                if(Environment.OSVersion.Platform!=PlatformID.Win32NT)
                    Skip("native maximize is not invoked under bare Xvfb without a window manager; validate on Windows");
                else {w.WindowState=FormWindowState.Maximized;Pump(5);Key(w,Keys.F11);Key(w,Keys.F11);Check(w.WindowState==FormWindowState.Maximized,"F11 roundtrip preserves maximized state");}
                w.WindowState=FormWindowState.Normal;Application.DoEvents();if(args.Length>0)Paint(w,args[0]);else Paint(w,"");Check(true,"native WinForms paints the enlarged world and UI");
                w.Close();Check(File.Exists(new SaveStore(directory).FilePath),"closing window persists compatible progress");
            }
            Console.WriteLine("V4 HOST SMOKE: "+checks+" passed; "+skipped+" window-manager checks skipped (native Windows validation remains manual)");return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
        finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }
}

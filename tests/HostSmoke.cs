using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using SuplaSP;
public static class HostSmoke
{
    static int checks;
    static void Check(bool yes,string name){if(!yes)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
    static void Call(GameWindow w,string name,object arg){typeof(GameWindow).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,new object[]{w,arg});}
    static void Key(GameWindow w,Keys k){Call(w,"Down",new KeyEventArgs(k));Call(w,"Up",new KeyEventArgs(k));}
    [STAThread] public static int Main(string[] args)
    {
        string folder=Path.Combine(Path.GetTempPath(),"SuplaHost-"+Guid.NewGuid().ToString("N"));
        try
        {
            SaveData save=new SaveData();save.Sound=save.Music=false;new SaveStore(folder).Save(save);
            using(GameWindow w=new GameWindow(folder))
            {
                w.Show();Application.DoEvents();Check(w.Model.State==GameState.Title,"host initialized title");
                Key(w,Keys.Enter);Check(w.Model.State==GameState.Select,"enter opens selection");
                Key(w,Keys.F);Check(w.Model.State==GameState.Settings,"map settings works");
                Key(w,Keys.Right);Check(w.Model.Save.Difficulty==2,"settings changes difficulty");
                Key(w,Keys.Escape);Check(w.Model.State==GameState.Select,"settings returns to map");
                Key(w,Keys.Enter);Check(w.Model.State==GameState.Playing,"host starts campaign");
                Key(w,Keys.J);Check(w.Model.State==GameState.Journal,"journal opens");
                Key(w,Keys.Escape);Check(w.Model.State==GameState.Playing,"journal closes to gameplay");
                Key(w,Keys.P);Check(w.Model.State==GameState.Pause,"pause opens");
                Key(w,Keys.O);Key(w,Keys.Escape);Check(w.Model.State==GameState.Pause,"pause settings returns to pause");
                Key(w,Keys.Back);Check(w.Model.State==GameState.Select,"backspace returns to tour map");
                Key(w,Keys.Enter);Key(w,Keys.Space);Check(w.Model.DashCooldown>0,"host dash routed");
                Key(w,Keys.R);Check(w.Model.PulseCooldown>0,"host pulse routed");
                Call(w,"MouseMotion",new MouseEventArgs(MouseButtons.None,0,480,300,0));
                FieldInfo field=typeof(GameWindow).GetField("input",BindingFlags.NonPublic|BindingFlags.Instance);
                InputState input=(InputState)field.GetValue(w);Check(Math.Abs(input.AimX-240)<1&&Math.Abs(input.AimY-150)<1,"mouse scales virtual coordinates");
                Call(w,"Down",new KeyEventArgs(Keys.D));Call(w,"WindowDeactivated",EventArgs.Empty);
                Check(w.Model.State==GameState.Pause&&input.MoveX==0,"focus loss pauses and clears input");
                Key(w,Keys.P);float x=w.Model.X;Call(w,"Down",new KeyEventArgs(Keys.D));
                for(int i=0;i<20;i++){Thread.Sleep(10);Application.DoEvents();}
                Call(w,"Up",new KeyEventArgs(Keys.D));Check(w.Model.Time>0&&w.Model.X>x,"real timer advances held movement");
                using(Bitmap capture=new Bitmap(w.ClientSize.Width,w.ClientSize.Height))
                {w.DrawToBitmap(capture,new Rectangle(0,0,capture.Width,capture.Height));if(args.Length>0)capture.Save(args[0]);}
                Check(true,"native WinForms paint completed");
                w.Close();Check(File.Exists(new SaveStore(folder).FilePath),"close persists progress");
            }
            Console.WriteLine("HOST SMOKE: "+checks+" passed (Mono/Xvfb; Windows still requires manual QA)");return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
        finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
}

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using SuplaSP;
public static class RenderSmoke
{
    public static int Main(string[] args)
    {
        string dir=args.Length>0?args[0]:"renders";Directory.CreateDirectory(dir);
        SaveData save=new SaveData();save.Unlocked=5;save.Sound=false;
        GameModel m=new GameModel(save,17);
        using(GameRenderer r=new GameRenderer())
        using(Bitmap canvas=new Bitmap(480,300))
        using(Graphics g=Graphics.FromImage(canvas))
        {
            m.State=GameState.Title;Shot(r,g,m,canvas,dir,"00-title");
            r.SelectedStage=2;m.State=GameState.Select;Shot(r,g,m,canvas,dir,"01-map");
            for(int i=0;i<5;i++)
            {
                m.StartStage(i);m.X=80;m.Y=180;m.MessageTime=0;
                if(i==1){m.HazardClock=2.95f;m.EscortStarted=true;}
                if(i==2)m.HazardClock=2.9f;
                if(i==3)m.Time=25;
                Shot(r,g,m,canvas,dir,"stage-"+(i+1));
            }
            m.StartStage(3);m.MessageTime=0;m.State=GameState.Journal;Shot(r,g,m,canvas,dir,"journal");
            m.State=GameState.Pause;Shot(r,g,m,canvas,dir,"pause");
            m.State=GameState.Results;Shot(r,g,m,canvas,dir,"results");
            m.State=GameState.Defeat;Shot(r,g,m,canvas,dir,"defeat");
            m.State=GameState.Settings;r.SettingIndex=1;Shot(r,g,m,canvas,dir,"settings");
            m.State=GameState.Credits;Shot(r,g,m,canvas,dir,"credits");
            m.State=GameState.Victory;Shot(r,g,m,canvas,dir,"victory");
            m.StartStage(4);m.RhythmMode=true;m.RhythmTime=3.3f;m.BeatPhase=.5f;m.RhythmBeat=5;m.RhythmHits=4;Shot(r,g,m,canvas,dir,"rhythm");
            m.StartStage(4);Stopwatch watch=Stopwatch.StartNew();for(int i=0;i<120;i++)r.Render(g,m,i/60f);watch.Stop();
            Console.WriteLine("Render smoke: 15 scenes, 120 frames; "+watch.ElapsedMilliseconds+" ms (offscreen Mono, not Windows FPS)");
        }
        return 0;
    }
    private static void Shot(GameRenderer r,Graphics g,GameModel m,Bitmap b,string dir,string name)
    {r.Render(g,m,2.35f);b.Save(Path.Combine(dir,name+".png"),ImageFormat.Png);}
}

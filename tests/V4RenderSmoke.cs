using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using SuplaSP;
public static class V4RenderSmoke
{
    static int checks,scenes;
    static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
    static void Shot(GameRenderer renderer,Graphics g,GameModel m,Bitmap b,string dir,string name)
    {
        // Test invulnerability must not hide the actor/cargo in the evidence frame.
        float invulnerable=m.Invulnerable;m.Invulnerable=0;
        try{renderer.Render(g,m,2.35f);}finally{m.Invulnerable=invulnerable;}
        b.Save(Path.Combine(dir,name+".png"),ImageFormat.Png);scenes++;
    }
    public static int Main(string[] args)
    {
        string dir=args.Length>0?args[0]:Path.Combine(Path.GetTempPath(),"SuplaV4-renders");Directory.CreateDirectory(dir);
        try
        {
            SaveData save=new SaveData();save.Unlocked=8;save.SecretUnlocked=true;save.Sound=save.Music=false;
            GameModel m=new GameModel(save,27);
            using(GameRenderer renderer=new GameRenderer())
            using(Bitmap canvas=new Bitmap(640,400))
            using(Graphics g=Graphics.FromImage(canvas))
            {
                for(int i=0;i<9;i++)
                {
                    m.StartStage(i);
                    SortedSet<int> acts=new SortedSet<int>();foreach(SceneDefinition frame in Catalog.Stages[i].Scenes)acts.Add(frame.Act);
                    int chapterFrames=0;
                    foreach(int act in acts)
                    {
                        typeof(GameModel).GetMethod("StartCutscene",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,new object[]{act});
                        int pages=m.SceneCount;
                        for(int page=1;page<=pages;page++)
                        {
                            if(m.ScenePage!=page)throw new Exception("story page counter mismatch in chapter "+i);
                            Shot(renderer,g,m,canvas,dir,"scene-"+(i+1)+"-"+act+"-"+page);chapterFrames++;
                            if(page<pages)m.AdvanceCutscene(false);
                        }
                    }
                    Check(chapterFrames==Catalog.Stages[i].Scenes.Count&&chapterFrames>=9,"chapter "+i+" every story frame is rendered with the correct page count");
                    m.StartStage(i);Shot(renderer,g,m,canvas,dir,"chapter-"+(i+1)+"-intro");m.AdvanceCutscene(true);m.MessageTime=0;
                    Shot(renderer,g,m,canvas,dir,"chapter-"+(i+1)+"-start");
                    m.X=m.WorldWidth/2;m.Y=m.WorldHeight/2;Shot(renderer,g,m,canvas,dir,"chapter-"+(i+1)+"-center");
                    PointF center=renderer.ScreenToWorld(320,204);
                    Check(Math.Abs(center.X-m.X)<1&&Math.Abs(center.Y-m.Y)<1,"chapter "+i+" camera maps viewport center to world position");
                    m.X=m.WorldWidth-30;m.Y=m.WorldHeight-30;Shot(renderer,g,m,canvas,dir,"chapter-"+(i+1)+"-exit-zone");
                    Check(renderer.CameraX>=0&&renderer.CameraY>=0&&renderer.CameraX<=m.WorldWidth-640&&renderer.CameraY<=m.WorldHeight-312,"chapter "+i+" camera clamps within large world bounds");
                }
                m.State=GameState.Title;Shot(renderer,g,m,canvas,dir,"00-title");
                renderer.SelectedStage=8;m.State=GameState.Select;Shot(renderer,g,m,canvas,dir,"01-tour-secret-unlocked");
                save.SecretUnlocked=false;Shot(renderer,g,m,canvas,dir,"02-tour-secret-locked");save.SecretUnlocked=true;
                m.State=GameState.Settings;renderer.SettingIndex=0;Shot(renderer,g,m,canvas,dir,"03-settings-top");renderer.SettingIndex=3;Shot(renderer,g,m,canvas,dir,"04-settings-motion");
                m.State=GameState.Credits;Shot(renderer,g,m,canvas,dir,"05-credits");
                for(int i=0;i<6;i++){m.State=GameState.Bestiary;renderer.JournalScroll=i;Shot(renderer,g,m,canvas,dir,"lore-"+(i+1));}
                m.StartStage(5);m.AdvanceCutscene(true);m.MessageTime=0;m.State=GameState.Journal;renderer.JournalScroll=0;Shot(renderer,g,m,canvas,dir,"journal-top");renderer.JournalScroll=5;Shot(renderer,g,m,canvas,dir,"journal-scroll");
                m.State=GameState.Pause;Shot(renderer,g,m,canvas,dir,"pause");m.State=GameState.Results;m.Score=12345;m.Stars=3;Shot(renderer,g,m,canvas,dir,"results");
                m.State=GameState.Defeat;m.ResultText="A producao precisa de outro ensaio. Os capitulos desbloqueados continuam salvos.";Shot(renderer,g,m,canvas,dir,"defeat");
                m.State=GameState.Victory;Shot(renderer,g,m,canvas,dir,"victory");
                m.State=GameState.Playing;m.RhythmMode=true;m.RhythmTime=2.1f;m.RhythmBeat=4;m.BeatPhase=.5f;m.RhythmHits=4;Shot(renderer,g,m,canvas,dir,"rhythm");m.RhythmMode=false;
                int[] bossStage={3,4,7};
                for(int i=0;i<3;i++)
                {
                    m.StartStage(bossStage[i]);m.AdvanceCutscene(true);m.Act=3;m.MessageTime=0;
                    typeof(GameModel).GetMethod("ActivateAct",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null);
                    foreach(Enemy e in m.Enemies)if(e.Kind==3){m.X=e.X-90;m.Y=e.Y+40;e.BossPhase=3;e.HP=e.MaxHP*.3f;e.Telegraph=e.TelegraphTime=.8f;e.TelegraphX=m.X;e.TelegraphY=m.Y;e.TelegraphRadius=105;e.AttackName="ATAQUE ANUNCIADO";}
                    Shot(renderer,g,m,canvas,dir,"boss-"+(i+1)+"-telegraph");
                }
                CaptureMechanic(renderer,g,m,canvas,dir,"delivery","cargo-delivery");
                CaptureMechanic(renderer,g,m,canvas,dir,"repair","repair-progress");
                CaptureMechanic(renderer,g,m,canvas,dir,"defend","defense-paused");
                m.Save.ReducedMotion=true;m.State=GameState.Title;renderer.Render(g,m,1);byte[] first=Png(canvas);renderer.Render(g,m,9);byte[] second=Png(canvas);
                Check(Equal(first,second),"reduced-motion title is stable across animation time");
                m.Save.ReducedMotion=false;renderer.Render(g,m,1);first=Png(canvas);renderer.Render(g,m,9);second=Png(canvas);
                Check(!Equal(first,second),"normal title has actual animated movement");
                m.StartStage(7);m.AdvanceCutscene(true);m.MessageTime=0;
                Stopwatch watch=Stopwatch.StartNew();for(int i=0;i<240;i++){m.X=180+(i*13)%1050;m.Y=150+(i*7)%650;renderer.Render(g,m,i/60f);}watch.Stop();
                IDictionary brushes=(IDictionary)typeof(GameRenderer).GetField("brushes",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(renderer);
                Check(brushes.Count<=768,"camera travel and animation keep cached GDI brushes bounded");
                Check(scenes>=50,"large-map zones menus cutscenes lore bosses and rhythm all render");
                Console.WriteLine("V4 RENDER SMOKE: "+checks+" passed; "+scenes+" PNG scenes; 240 offscreen frames "+watch.ElapsedMilliseconds+" ms (not Windows FPS)");
            }
            return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
    static void CaptureMechanic(GameRenderer renderer,Graphics g,GameModel m,Bitmap canvas,string dir,string type,string name)
    {
        Quest selected=null;
        for(int stage=0;stage<9&&selected==null;stage++)
        {
            m.StartStage(stage);m.AdvanceCutscene(true);
            foreach(Quest quest in m.Quests)if(quest.Type==type){selected=quest;break;}
        }
        if(selected==null)throw new Exception("No playable quest for mechanic screenshot: "+type);
        m.Act=selected.Act;typeof(GameModel).GetMethod("ActivateAct",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null);
        m.State=GameState.Playing;m.Invulnerable=100000;m.Enemies.Clear();m.MessageTime=0;
        if(type=="delivery")
        {
            foreach(WorldItem item in m.Items)if(item.Active&&item.QuestId==selected.Id&&item.Kind=="cargo")
            {m.X=item.X;m.Y=item.Y;m.Interact();break;}
            Check(m.Carrying&&m.DeliveryTarget!=null,"delivery screenshot represents an actual carried volume and recipient");
        }
        else if(type=="repair")
        {
            foreach(Npc npc in m.Npcs)if(npc.Role=="repair"&&npc.QuestId==selected.Id){m.X=npc.X;m.Y=npc.Y;break;}
            for(int i=0;i<25;i++){m.Enemies.Clear();m.Update(.05f,new InputState{InteractHeld=true});}
            Check(m.RepairProgress>0&&m.RepairProgress<GameModel.RepairDuration,"repair screenshot represents partial held work rather than a mock overlay");
        }
        else
        {
            Npc point=null;foreach(Npc npc in m.Npcs)if(npc.Role=="defend"&&npc.QuestId==selected.Id){point=npc;break;}
            if(point==null)throw new Exception("Defense target missing for screenshot");
            m.X=point.X<m.WorldWidth/2?point.X+400:point.X-400;m.Y=point.Y;m.Update(.05f,new InputState());
            Check(m.DefensePaused,"defense screenshot represents a real paused protection event");
        }
        m.MessageTime=0;Shot(renderer,g,m,canvas,dir,name);
    }
    static byte[] Png(Bitmap b){using(MemoryStream stream=new MemoryStream()){b.Save(stream,ImageFormat.Png);return stream.ToArray();}}
    static bool Equal(byte[] a,byte[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
}

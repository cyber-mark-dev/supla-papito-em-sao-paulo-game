using System;
using System.Collections.Generic;
using System.Reflection;
using SuplaSP;
public static class V4QuestTests
{
    static int passed;static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;Console.WriteLine("PASS "+name);}
    static void Tick(GameModel m,float dt,bool held=false)
    {
        m.Enemies.RemoveAll(delegate(Enemy e){return e.Kind!=3;});m.HP=10000;m.Invulnerable=10000;m.ObjectiveHP=100;
        m.Update(dt,new InputState{AimX=m.X+100,AimY=m.Y,InteractHeld=held});
    }
    static void Item(GameModel m,WorldItem i){m.X=i.X;m.Y=i.Y;m.Interact();if(i.Kind=="landmark")Tick(m,.02f);}
    static void FinishRhythm(GameModel m)
    {
        int beat=-1;
        for(int i=0;i<800&&m.RhythmMode;i++)
        {Tick(m,.02f);if(m.RhythmTime>=0&&m.RhythmBeat!=beat&&m.BeatPhase>.4f&&m.BeatPhase<.6f){m.RhythmTap();beat=m.RhythmBeat;}}
        Check(!m.RhythmMode,"rhythm completed stage "+m.Stage);
    }
    static void Boss(GameModel m)
    {
        Enemy boss=null;foreach(Enemy e in m.Enemies)if(e.Kind==3)boss=e;
        Check(boss!=null,"boss spawn stage "+m.Stage);
        for(int i=0;i<2;i++)
        {
            boss.Invulnerable=false;typeof(GameModel).GetMethod("ApplyDamage",Hidden).Invoke(m,new object[]{boss,100000f});
            typeof(GameModel).GetMethod("UpdateBoss",Hidden).Invoke(m,new object[]{boss,.02f});
        }
        Check(boss.BossPhase==3,"boss progressed through three phases stage "+m.Stage);
        boss.Invulnerable=false;m.Bullets.Add(new Bullet{X=boss.X,Y=boss.Y,Damage=100000,Life=1});Tick(m,.02f);
        Check(m.BossDefeated,"boss defeat through real bullet collision stage "+m.Stage);
        if(m.RhythmMode)FinishRhythm(m);
    }
    public static int Main()
    {
        try{
        SaveData save=new SaveData();save.Unlocked=8;save.SecretUnlocked=true;
        for(int stage=0;stage<9;stage++)
        {
            GameModel m=new GameModel(save,12);m.StartStage(stage);m.AdvanceCutscene(true);m.Invulnerable=10000;int maxLoops=0;
            while(m.Act<=3&&maxLoops++<8)
            {
                if(m.State==GameState.Cutscene)m.AdvanceCutscene(true);int act=m.Act;
                List<Quest> active=new List<Quest>(m.Quests);
                foreach(Quest q in active)
                {
                    if(!q.Active||q.Done)continue;
                    if(q.Type=="switch"||q.Type=="sequence")
                    {string[] order={"switch0","switch2","switch1"};foreach(string kind in order)foreach(WorldItem i in m.Items)if(i.QuestId==q.Id&&i.Kind==kind)Item(m,i);}
                    if(q.Type=="delivery")
                    {
                        foreach(WorldItem cargo in new List<WorldItem>(m.Items))
                        {
                            if(cargo.QuestId!=q.Id||cargo.Collected||!cargo.Active)continue;
                            int before=q.Current;Item(m,cargo);Check(m.Carrying&&q.Current==before,"cargo pickup does not complete delivery "+q.Id);
                            Npc recipient=m.DeliveryTarget;Check(recipient!=null,"delivery recipient exists "+q.Id);
                            m.X=recipient.X;m.Y=recipient.Y;m.Interact();Check(!m.Carrying&&q.Current==before+1,"cargo handoff progresses "+q.Id);
                        }
                    }
                    if(q.Type=="repair")
                    {
                        foreach(Npc target in m.Npcs)
                        {
                            if(target.QuestId!=q.Id||target.Role!="repair"||target.Done)continue;
                            m.X=target.X;m.Y=target.Y;m.Interact();
                            for(int step=0;step<60&&!target.Done;step++)Tick(m,.05f,true);
                            Check(target.Done,"held interaction repairs target "+target.Id);
                        }
                    }
                    if(q.Type=="circuit")
                    {
                        for(int step=1;step<=q.Target;step++)foreach(WorldItem checkpoint in m.Items)
                        {
                            if(checkpoint.QuestId!=q.Id||!checkpoint.Id.EndsWith("."+step))continue;
                            m.X=checkpoint.X;m.Y=checkpoint.Y;Tick(m,.02f);Check(checkpoint.Collected,"visit ordered checkpoint "+checkpoint.Id);
                        }
                    }
                    if(q.Type=="collect"||q.Type=="timed"||q.Type=="explore")
                    {foreach(WorldItem i in new List<WorldItem>(m.Items))if(i.QuestId==q.Id&&!i.Collected&&i.Active)Item(m,i);}
                    if(q.Type=="interact")
                    {foreach(Npc n in m.Npcs)if(n.QuestId==q.Id){m.X=n.X;m.Y=n.Y;m.Interact();}}
                    if(q.Type=="escort")
                    {
                        foreach(Npc n in m.Npcs)if(n.QuestId==q.Id)
                        {
                            m.X=n.X;m.Y=n.Y;m.Interact();
                            for(int i=0;i<4000&&!n.Done;i++){m.X=n.X+30;m.Y=n.Y;Tick(m,.05f);}
                            Check(n.Done,"escort reaches actual goal stage "+stage+" act "+act);
                        }
                    }
                    if(q.Type=="kill")
                    {
                        for(int k=0;k<q.Target;k++)
                        {
                            typeof(GameModel).GetMethod("AddEnemy",Hidden).Invoke(m,new object[]{m.X+90,m.Y,0,-1});Enemy target=m.Enemies[m.Enemies.Count-1];
                            m.Bullets.Add(new Bullet{X=target.X,Y=target.Y,Damage=100000,Life=1});m.Invulnerable=10000;m.Update(.02f,new InputState());
                        }
                        Check(q.Done,"real combat kill objective "+q.Id);
                    }
                    if(q.Type=="boss")Boss(m);
                    if(q.Type=="rhythm"&&!q.Done)
                    {foreach(Npc n in m.Npcs)if(n.QuestId==q.Id){m.X=n.X;m.Y=n.Y;m.Interact();}if(m.RhythmMode)FinishRhythm(m);}
                }
                // Run the real event clock. Enemy combat is isolated in dedicated combat tests.
                for(int i=0;i<8000&&m.Act==act&&!m.ReadyToExit();i++)
                {
                    if(m.State!=GameState.Playing)break;
                    foreach(Quest defense in m.Quests)if(defense.Active&&!defense.Done&&defense.Type=="defend")
                        foreach(Npc point in m.Npcs)if(point.QuestId==defense.Id&&point.Role=="defend"){m.X=point.X;m.Y=point.Y;}
                    Tick(m,.05f);
                }
                foreach(Quest q in m.Quests)if(!q.Optional&&q.Act==act)Check(q.Done,"mandatory "+q.Id);
                if(m.ReadyToExit())break;
            }
            Check(m.ReadyToExit(),"stage exit ready "+stage);
            Check(m.Time>=314.999f,"stage active minimum 315 seconds "+stage);
            m.X=m.ExitX;m.Y=m.ExitY;m.Interact();
            Check(m.State==GameState.Cutscene,"chapter outro starts "+stage);m.AdvanceCutscene(true);
            Check(m.State==(stage>=7?GameState.Victory:GameState.Results),"complete stage "+stage);
            Check(save.Completed[stage],"save completion "+stage);
        }
        Check(save.QuestFlags.Contains("masp.vinyl")&&save.QuestFlags.Contains("galeria.zine")&&save.QuestFlags.Contains("augusta.invite"),"all three optional secret route flags persist");
        Console.WriteLine("V4 QUEST TESTS PASSED: "+passed);return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

using System;
using SuplaSP;
public static class ModelTests
{
    private static int count;
    static void Check(bool result,string name){count++;if(!result)throw new Exception("FAIL: "+name);Console.WriteLine("PASS "+name);}
    static GameModel New(int stage){SaveData s=new SaveData();s.Unlocked=5;GameModel m=new GameModel(s,42);m.StartStage(stage);m.Invulnerable=1000;return m;}
    static void At(GameModel m,float x,float y){m.X=x;m.Y=y;m.Interact();}
    static void Item(GameModel m,string kind){foreach(WorldItem i in m.Items)if(i.Kind==kind){At(m,i.X,i.Y);return;}throw new Exception("Missing item "+kind);}
    static void Tick(GameModel m,float seconds){InputState input=new InputState();for(int i=0;i<(int)(seconds*50);i++){m.Enemies.Clear();m.Update(.02f,input);}}
    static Quest Q(GameModel m,string id){foreach(Quest q in m.Quests)if(q.Id==id)return q;throw new Exception(id);}
    public static int Main()
    {
        try {
        SaveData fresh=new SaveData();GameModel locked=new GameModel(fresh,1);locked.StartStage(4);Check(locked.State==GameState.Title,"locked stage cannot start");
        GameModel m=New(0);Check(m.Items.Count==7,"Paulista contains cases, side quest, secret, heal");
        At(m,m.ExitX,m.ExitY);Check(m.State==GameState.Playing,"exit requires objective");
        Item(m,"case"); // Repeated interaction must not duplicate progress.
        m.Interact();Check(m.Collected==1,"item collected once");
        foreach(WorldItem i in m.Items)if(i.Kind=="case"&&!i.Collected)At(m,i.X,i.Y);
        Check(m.Collected==3&&m.ReadyToExit(),"all three cases enable exit");
        Item(m,"vinyl");foreach(WorldItem i in m.Items)if(i.Kind=="vinyl"&&!i.Collected)At(m,i.X,i.Y);
        At(m,66,226);Check(m.OptionalDone&&Q(m,"side").Done,"vinyl side quest turns in to NPC");
        Item(m,"zine");int saved=0;m.Persist=delegate(SaveData s){saved++;};At(m,m.ExitX,m.ExitY);
        Check(m.State==GameState.Results&&m.Stars==3,"Paulista three-star result");
        Check(m.Save.Completed[0]&&m.Save.Secrets[0]&&saved==1,"result persists completed secret and callback");
        int oldScore=m.Save.BestScores[0];m.Retry();Check(m.Collected==0&&m.Save.BestScores[0]==oldScore,"retry resets stage and preserves progress");
        m.TogglePause();float time=m.Time;m.Update(.05f,new InputState());Check(m.Time==time,"paused simulation does not advance");
        m.ToggleJournal();Check(m.State==GameState.Journal,"journal opens from pause");m.ToggleJournal();Check(m.State==GameState.Pause,"journal returns to previous pause");
        m.TogglePause();m.Dash(1,0);float x=m.X;m.Update(.02f,new InputState());Check(m.X>x&&m.DashCooldown>0,"dash moves and starts cooldown");
        m.X=104;m.Y=99;m.Dash(1,0);for(int i=0;i<30;i++)m.Update(.02f,new InputState{MoveX=1});Check(m.X<=105.1f,"solid canteiro blocks movement");
        m=New(1);At(m,72,148);Check(m.EscortStarted,"NPC interaction starts escort");
        float nx=m.Npcs[0].X;m.X=450;m.Y=240;Tick(m,1);Check(Math.Abs(m.Npcs[0].X-nx)<.01,"escort waits when player too far");
        Item(m,"battery");Check(m.OptionalDone&&Q(m,"side").Done,"escort optional battery quest");
        for(int i=0;i<1000&&!m.Npcs[0].Done;i++){m.X=m.Npcs[0].X+20;m.Y=m.Npcs[0].Y;m.Enemies.Clear();m.Update(.02f,new InputState());}
        Check(m.Npcs[0].Done&&m.ReadyToExit(),"escort reaches club through real updates");At(m,m.ExitX,m.ExitY);Check(m.State==GameState.Results,"Augusta completion");
        m=New(2);Item(m,"amp");Check(m.Collected==0,"amp is gated behind power puzzle");
        Item(m,"switch1");Check(m.SwitchProgress==0&&m.Enemies.Count==3,"wrong panel resets and spawns challenge");
        Item(m,"switch0");Item(m,"switch2");Item(m,"switch1");Check(m.SwitchProgress==3,"SOL RAIO LUA puzzle succeeds");
        Item(m,"amp");Check(m.ReadyToExit()&&!m.OptionalDone,"imperfect circuit completes main without perfect reward");At(m,m.ExitX,m.ExitY);Check(m.State==GameState.Results,"Centro completion");
        m=New(2);Item(m,"switch0");Item(m,"switch2");Item(m,"switch1");Item(m,"amp");Check(m.OptionalDone,"perfect circuit optional reward");
        m=New(3);At(m,73,102);Check(m.Recruited==0,"band recruitment waits for arrival");Tick(m,11);At(m,73,102);Check(m.Recruited==1,"Bia recruits after 10s");Tick(m,14);At(m,403,221);Check(m.Recruited==2,"Duda recruits after 24s");Tick(m,21);Check(m.ReadyToExit()&&m.OptionalDone,"defense requires 45s and both band members");At(m,m.ExitX,m.ExitY);Check(m.State==GameState.Results,"rehearsal completes");
        m=New(3);m.ObjectiveHP=0;m.Update(.02f,new InputState());Check(m.State==GameState.Defeat,"destroyed amplifier defeats stage");
        m=New(1);At(m,72,148);m.Npcs[0].HP=0;m.Update(.02f,new InputState());Check(m.State==GameState.Defeat,"lost technician defeats stage");
        m=New(4);Enemy boss=m.Enemies[0];m.Bullets.Add(new Bullet{X=boss.X,Y=boss.Y,Life=1,Damage=10000});m.Update(.02f,new InputState());
        Check(m.RhythmMode&&m.BossDefeated&&m.Enemies.Count==0&&m.Bullets.Count==0,"boss kill transitions safely while processing bullets");
        int taps=0,last=-1;
        for(int i=0;i<800&&m.State==GameState.Playing;i++)
        {m.Update(.02f,new InputState());if(m.RhythmTime>=0&&m.RhythmBeat!=last&&m.BeatPhase>.4f&&m.BeatPhase<.6f){m.RhythmTap();m.RhythmTap();last=m.RhythmBeat;taps++;}}
        Check(m.State==GameState.Victory&&m.RhythmHits==12&&taps==12,"rhythm allows exactly one hit each beat and wins campaign");
        Check(m.Save.Completed[4]&&m.Save.TotalWins==1&&m.Save.Achievements.Contains("Papito tomou Sao Paulo"),"campaign victory persisted");
        m=New(4);boss=m.Enemies[0];m.X=boss.X;m.Y=boss.Y;boss.HP=1;m.Pulse();Check(m.RhythmMode,"boss kill by pulse has safe collection iteration");
        for(int i=0;i<480;i++)m.Update(.02f,new InputState());Check(m.State==GameState.Playing&&m.RhythmHits==0&&m.RhythmTime<1,"failed rhythm retries without losing campaign");
        GameModel cue=New(4);Enemy cueBoss=cue.Enemies[0];cue.Bullets.Add(new Bullet{X=cueBoss.X,Y=cueBoss.Y,Life=1,Damage=10000});cue.Update(.02f,new InputState());cue.Sounds.Clear();
        for(int i=0;i<110;i++)cue.Update(.02f,new InputState());Check(!cue.Sounds.Contains("rhythm"),"metronome is silent before beat center");
        for(int i=0;i<8;i++)cue.Update(.02f,new InputState());int beatCues=0;foreach(string sound in cue.Sounds)if(sound=="rhythm")beatCues++;
        Check(beatCues==1,"metronome cues exactly once at visual beat center");
        m=New(0);m.Invulnerable=0;m.HP=0;m.Update(.02f,new InputState());Check(m.State==GameState.Defeat,"zero health triggers defeat");m.Retry();Check(m.HP==m.MaxHP&&m.State==GameState.Playing,"retry restores full health");
        Console.WriteLine("MODEL TESTS PASSED: "+count);return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

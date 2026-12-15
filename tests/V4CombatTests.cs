using System;
using System.Collections.Generic;
using System.Reflection;
using SuplaSP;
public static class V4CombatTests
{
    private static int count;
    private static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);count++;Console.WriteLine("PASS "+name);}
    private static GameModel Empty(int stage)
    {
        SaveData save=new SaveData();save.Unlocked=8;save.SecretUnlocked=true;
        GameModel m=new GameModel(save,87);m.StartStage(stage);m.AdvanceCutscene(true);m.Obstacles.Clear();m.Npcs.Clear();m.Enemies.Clear();m.Bullets.Clear();m.Invulnerable=100000;m.X=450;m.Y=400;return m;
    }
    private static void Step(GameModel m,float dt)
    {m.Enemies.RemoveAll(delegate(Enemy e){return e.Kind<3;});m.Bullets.Clear();m.Sounds.Clear();m.Update(dt,new InputState());}
    private static Enemy Boss(GameModel m,int id)
    {
        m.Act=3;typeof(GameModel).GetMethod("ActivateAct",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null);
        foreach(Enemy e in m.Enemies)if(e.Kind==3){e.X=650;e.Y=400;e.PhaseTime=2;e.Cooldown=0;return e;}throw new Exception("boss missing "+id);
    }
    private static void Shoot(GameModel m,Enemy target,float damage,float vx)
    {m.Bullets.Add(new Bullet{X=target.X,Y=target.Y,VX=vx,Life=1,Damage=damage});m.Update(.01f,new InputState());}
    private static void WaitOpen(GameModel m,Enemy e)
    {for(int i=0;i<600&&m.Enemies.Contains(e)&&e.Invulnerable;i++)Step(m,.025f);}
    private static void TestBossPhases()
    {
        int[] stages={3,4,7};
        for(int id=0;id<3;id++)
        {
            GameModel m=Empty(stages[id]);Enemy boss=Boss(m,id);Step(m,.02f);
            Check(boss.MaxHP>=2000,"boss "+id+" has sustained fight health budget");
            Check(boss.Telegraph>0,"boss "+id+" telegraphs its first attack before execution");
            if(id<2){float hp=boss.HP;Shoot(m,boss,99999,0);Check(boss.HP==hp,"boss "+id+" rejects damage while guarding");}
            WaitOpen(m,boss);Check(!boss.Invulnerable,"boss "+id+" opens a real attack recovery window");
            Shoot(m,boss,99999,0);Check(m.Enemies.Contains(boss)&&boss.HP>0&&boss.BossPhase==2,"boss "+id+" cannot lose all phases to a huge single hit");
            float phaseHP=boss.HP;Shoot(m,boss,99999,0);Check(boss.HP==phaseHP,"boss "+id+" phase transition has readable temporary protection");
            WaitOpen(m,boss);Shoot(m,boss,99999,0);Check(m.Enemies.Contains(boss)&&boss.HP>0&&boss.BossPhase==3,"boss "+id+" reaches its distinct third phase");
            WaitOpen(m,boss);Shoot(m,boss,99999,0);Check(!m.Enemies.Contains(boss)&&m.BossDefeated,"boss "+id+" can be defeated through damage windows");
            Check(m.State!=GameState.Defeat,"boss "+id+" transition completes without exception or invalid collection access");
            if(id==2)Check(m.RhythmMode,"final boss defeat starts the encore rhythm objective");
        }
    }
    private static void TestAttackSpecifics()
    {
        GameModel m=Empty(3);m.X=450;m.Y=400;Enemy boss=Boss(m,0);Step(m,.01f);
        Check(boss.AttackPattern==1&&boss.TelegraphX==450&&boss.TelegraphY==400,"feedback fan records the announced target");
        m.X=650;m.Y=650;
        for(int i=0;i<100&&m.Bullets.Count==0;i++){m.Enemies.RemoveAll(delegate(Enemy e){return e.Kind<3;});m.Update(.02f,new InputState());}
        float sx=0,sy=0;int shots=0;foreach(Bullet b in m.Bullets)if(b.Hostile){sx+=b.VX;sy+=b.VY;shots++;}
        Check(shots>=7&&sx<0&&Math.Abs(sy)<2,"feedback fan respects snapshot instead of retargeting after a dodge");
        m=Empty(4);boss=Boss(m,1);Step(m,.01f);Check(boss.AttackPattern==2&&boss.Telegraph>0&&!String.IsNullOrWhiteSpace(boss.AttackName),"Dono da Lista announces a charge in phase one");
        for(int i=0;i<80&&boss.ChargeTime<=0;i++)Step(m,.02f);
        Check(boss.ChargeTime>0&&boss.VulnerableTime>1,"Dono da Lista charge creates an exploitable recovery window");
        m=Empty(3);boss=Boss(m,0);boss.BossPhase=3;boss.HP=boss.MaxHP*.3f;boss.AttackPattern=1;boss.Cooldown=0;boss.PhaseTime=2;Step(m,.01f);
        for(int i=0;i<80&&m.Bullets.Count==0;i++){m.Enemies.RemoveAll(delegate(Enemy e){return e.Kind<3;});m.Update(.02f,new InputState());}
        shots=0;foreach(Bullet b in m.Bullets)if(b.Hostile)shots++;
        Check(boss.AttackName.IndexOf("parede",StringComparison.OrdinalIgnoreCase)>=0&&shots>=12,"Rei do Chiado third phase introduces crossed feedback channels");
        m=Empty(7);boss=Boss(m,2);boss.BossPhase=3;boss.HP=boss.MaxHP*.3f;boss.AttackPattern=1;boss.Cooldown=0;boss.PhaseTime=2;Step(m,.01f);
        for(int i=0;i<80&&m.Bullets.Count==0;i++)m.Update(.02f,new InputState());
        shots=0;foreach(Bullet b in m.Bullets)if(b.Hostile)shots++;
        Check(shots>=16&&m.Enemies.Count>=3,"Maestro final phase combines radial pressure and assistants");
    }
    private static void TestNormalEnemiesAndMovement()
    {
        GameModel m=Empty(0);m.X=450;m.Y=400;
        Enemy guard=new Enemy{Kind=1,Name="test guard",X=300,Y=400,HP=1000,MaxHP=1000,Radius=15,Angle=0,Cooldown=100,Speed=0};m.Enemies.Add(guard);
        Shoot(m,guard,100,-1);float frontDamage=1000-guard.HP;float before=guard.HP;Shoot(m,guard,100,1);float backDamage=before-guard.HP;
        Check(frontDamage>0&&frontDamage<backDamage,"normal guard blocks frontal sound more than rear sound");
        m.X=300;m.Y=400;m.Pulse();Check(guard.GuardBrokenTime>0,"pulse breaks the normal guard stance");
        before=guard.HP;Shoot(m,guard,100,-1);Check(before-guard.HP>frontDamage,"broken guard exposes frontal vulnerability");
        m=Empty(0);Enemy technician=new Enemy{Kind=2,X=300,Y=400,HP=1000,MaxHP=1000,Radius=11,Cooldown=0,Speed=0};m.Enemies.Add(technician);m.Update(.01f,new InputState());
        Check(technician.Telegraph>0&&m.Bullets.Count==0,"feedback technician warns before its projectile");
        for(int i=0;i<60&&m.Bullets.Count==0;i++)m.Update(.02f,new InputState());
        Check(m.Bullets.Count>0&&m.Bullets[0].Hostile,"feedback technician executes the warned attack");
        m=Empty(0);m.X=150;m.Y=220;m.Obstacles.Add(new Obstacle{X=200,Y=100,W=8,H=300,Kind="wall",Solid=true});m.Dash(1,0);
        for(int i=0;i<10;i++)m.Update(.025f,new InputState());Check(m.X<=191,"dash substeps cannot tunnel through a narrow solid prop");
        m=Empty(0);m.Invulnerable=0;m.HP=0;m.Time=104.99f;foreach(Quest q in m.Quests)if(q.Act==1&&!q.Optional){q.Done=true;q.Current=q.Target;}
        m.Update(.02f,new InputState());Check(m.State==GameState.Defeat&&m.Act==1,"lethal damage at an act gate cannot be bypassed by a cutscene transition");
    }
    private static void TestBoundedLongSimulation()
    {
        GameModel m=Empty(0);m.X=720;m.Y=480;long before=GC.GetTotalMemory(true);bool bounded=true;
        int originalItems=m.Items.Count;
        for(int i=0;i<36000;i++)
        {
            if(i%120==0)m.Pulse();
            InputState input=new InputState{Firing=true,AimX=720+(float)Math.Cos(i*.01)*300,AimY=480+(float)Math.Sin(i*.01)*300};
            m.Update(.05f,input);
            if(m.Enemies.Count>26||m.Bullets.Count>220||m.Particles.Count>450||m.Sounds.Count>40||m.Items.Count>180||m.State!=GameState.Playing)bounded=false;
        }
        long after=GC.GetTotalMemory(true);
        Check(bounded&&m.Time>1790&&m.Items.Count>=originalItems,"thirty simulated minutes keep enemies bullets particles cues and pickups bounded");
        Check(after-before<16*1024*1024,"long simulation retained managed memory stays below a 16 MiB growth allowance");
    }
    public static int Main()
    {
        try{TestBossPhases();TestAttackSpecifics();TestNormalEnemiesAndMovement();TestBoundedLongSimulation();Console.WriteLine("V4 COMBAT TESTS: "+count+" passed");return 0;}
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

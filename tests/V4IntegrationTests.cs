using System;
using System.Collections.Generic;
using System.Reflection;
using SuplaSP;
public static class V4IntegrationTests
{
    private static int checks;
    private static readonly MethodInfo Movement=typeof(GameModel).GetMethod("MovePlayer",BindingFlags.Instance|BindingFlags.NonPublic);
    private static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
    private static GameModel New(int stage)
    {SaveData s=new SaveData();s.Unlocked=8;s.SecretUnlocked=true;GameModel m=new GameModel(s,93+stage);m.StartStage(stage);m.AdvanceCutscene(true);m.Invulnerable=100000;return m;}
    private static void UpdateIsolated(GameModel m,float dt)
    {
        m.Enemies.RemoveAll(delegate(Enemy e){return e.Kind<3;});m.Bullets.Clear();m.Sounds.Clear();
        if(m.State==GameState.Cutscene)m.AdvanceCutscene(true);
        m.Update(dt,new InputState());
        if(m.State==GameState.Defeat)throw new Exception("isolated quest simulation defeated: "+m.ResultText);
    }
    private static void Tick(GameModel m,float seconds)
    {for(int i=0;i<(int)Math.Ceiling(seconds/.05f);i++)UpdateIsolated(m,.05f);}
    private static bool Near(bool[,] visited,float x,float y,float radius)
    {
        for(int ix=0;ix<visited.GetLength(0);ix++)for(int iy=0;iy<visited.GetLength(1);iy++)
            if(visited[ix,iy]&&GameModel.Distance(20+ix*12,20+iy*12,x,y)<radius)return true;
        return false;
    }
    // Calls the production movement method, including dash substeps and collisions.
    // This deliberately does not duplicate the collision implementation.
    private static bool[,] Explore(GameModel m)
    {
        int width=(int)((m.WorldWidth-40)/12)+1,height=(int)((m.WorldHeight-40)/12)+1;
        bool[,] visited=new bool[width,height];Queue<int> queue=new Queue<int>();
        int sx=(int)Math.Round((m.X-20)/12),sy=(int)Math.Round((m.Y-20)/12);
        float spawnX=m.X,spawnY=m.Y;bool attached=false;
        for(int offset=0;offset<4&&!attached;offset++)for(int ax=-offset;ax<=offset&&!attached;ax++)for(int ay=-offset;ay<=offset&&!attached;ay++)
        {
            int ix=sx+ax,iy=sy+ay;if(ix<0||ix>=width||iy<0||iy>=height)continue;
            float tx=20+ix*12,ty=20+iy*12;m.X=spawnX;m.Y=spawnY;
            Movement.Invoke(m,new object[]{tx-spawnX,ty-spawnY});
            if(Math.Abs(m.X-tx)<.01&&Math.Abs(m.Y-ty)<.01){sx=ix;sy=iy;attached=true;}
        }
        if(!attached)throw new Exception("cannot attach real spawn to movement grid in stage "+m.Stage);
        visited[sx,sy]=true;queue.Enqueue(sx*height+sy);int[] dx={1,-1,0,0},dy={0,0,1,-1};
        while(queue.Count>0)
        {
            int node=queue.Dequeue(),ix=node/height,iy=node%height;
            for(int d=0;d<4;d++)
            {
                int nx=ix+dx[d],ny=iy+dy[d];if(nx<0||nx>=width||ny<0||ny>=height||visited[nx,ny])continue;
                m.X=20+ix*12;m.Y=20+iy*12;Movement.Invoke(m,new object[]{(float)dx[d]*12,(float)dy[d]*12});
                if(Math.Abs(m.X-(20+nx*12))>.01||Math.Abs(m.Y-(20+ny*12))>.01)continue;
                visited[nx,ny]=true;queue.Enqueue(nx*height+ny);
            }
        }
        return visited;
    }
    private static void TestCatalogAndNavigation()
    {
        Check(Catalog.Stages.Length==9,"eight main chapters plus secret chapter exist");
        Check(Catalog.Bosses.Length>=3,"three named bosses have definitions");
        HashSet<int> bosses=new HashSet<int>();HashSet<string> themes=new HashSet<string>();HashSet<string> requiredTypes=new HashSet<string>();int frameCount=0;
        for(int stage=0;stage<9;stage++)
        {
            StageDefinition d=Catalog.Stages[stage];GameModel m=New(stage);
            Check(m.WorldWidth>1000&&m.WorldHeight>650,"chapter "+stage+" world is larger than viewport");
            Check(d.MinSeconds>300,"chapter "+stage+" requires more than five active minutes");
            Check(m.CanOccupy(m.X,m.Y,9),"chapter "+stage+" spawn is free of solids");
            bool[,] reachable=Explore(m);bool allItems=true,allNpc=true,escortGoals=true;int count=0;
            foreach(bool cell in reachable)if(cell)count++;
            foreach(WorldItem i in m.Items)if(!Near(reachable,i.X,i.Y,40)){allItems=false;Console.WriteLine("UNREACHABLE ITEM stage="+stage+" id="+i.Id+" at "+i.X+","+i.Y);}
            foreach(Npc n in m.Npcs)
            {
                if(!Near(reachable,n.X,n.Y,44)){allNpc=false;Console.WriteLine("UNREACHABLE NPC stage="+stage+" id="+n.Id);}
                if(n.Role=="escort"&&!Near(reachable,n.GoalX,n.GoalY,24)){escortGoals=false;Console.WriteLine("UNREACHABLE ESCORT GOAL stage="+stage+" id="+n.Id);}
            }
            Check(count>2000,"chapter "+stage+" has a connected navigable world ("+count+" cells)");
            Check(allItems,"chapter "+stage+" every quest item and secret can be reached through production movement");
            Check(allNpc&&escortGoals,"chapter "+stage+" every NPC and escort goal is reachable");
            Check(Near(reachable,m.ExitX,m.ExitY,44),"chapter "+stage+" exit is reachable");
            bool[] acts=new bool[3];HashSet<string> ids=new HashSet<string>();bool unique=true,refs=true,targets=true;
            foreach(QuestDefinition q in d.Quests)
            {
                if(!ids.Add(q.Id))unique=false;if(!q.Optional&&q.Act>=1&&q.Act<=3)acts[q.Act-1]=true;
                if(q.Target<1)targets=false;if(!q.Optional)requiredTypes.Add(q.Type);
                if(q.Type=="collect"||q.Type=="explore"||q.Type=="timed"||q.Type=="switch"||q.Type=="sequence"||q.Type=="circuit"||q.Type=="delivery")
                {int items=0;foreach(ItemDefinition item in d.Items)if(item.QuestId==q.Id)items++;if(items<q.Target){targets=false;Console.WriteLine("INSUFFICIENT ITEMS "+q.Id+" "+items+"/"+q.Target);}}
                if(q.Type=="interact")
                {int interactions=0;foreach(NpcDefinition n in d.Npcs)if(n.QuestId==q.Id)interactions++;foreach(ItemDefinition item in d.Items)if(item.QuestId==q.Id)interactions++;if(interactions<q.Target)targets=false;}
                if(q.Type=="delivery")
                {int receivers=0;foreach(NpcDefinition n in d.Npcs)if(n.QuestId==q.Id&&n.Role=="delivery")receivers++;if(receivers==0)targets=false;}
                if(q.Type=="repair")
                {int repairs=0;foreach(NpcDefinition n in d.Npcs)if(n.QuestId==q.Id&&n.Role=="repair")repairs++;if(repairs<q.Target)targets=false;}
                if(q.Type=="circuit")
                {for(int step=1;step<=q.Target;step++){bool found=false;foreach(ItemDefinition item in d.Items)if(item.QuestId==q.Id&&item.Id.EndsWith("."+step))found=true;if(!found)targets=false;}}
            }
            foreach(ItemDefinition item in d.Items)if(item.QuestId.Length>0&&!ids.Contains(item.QuestId))refs=false;
            foreach(NpcDefinition n in d.Npcs)if(n.QuestId.Length>0&&!ids.Contains(n.QuestId))refs=false;
            Check(acts[0]&&acts[1]&&acts[2],"chapter "+stage+" has mandatory objectives in all three acts");
            Check(unique&&refs&&targets,"chapter "+stage+" quest IDs links and target counts are coherent");
            Check(d.Scenes.Count>=9,"chapter "+stage+" has at least nine story frames");
            bool readable=true;foreach(SceneDefinition frame in d.Scenes){frameCount++;if(frame.Text.Length>190||String.IsNullOrWhiteSpace(frame.Text))readable=false;}
            Check(readable,"chapter "+stage+" every subtitle is nonempty and at most 190 characters");
            if(d.BossId>=0)bosses.Add(d.BossId);themes.Add(d.Theme);
        }
        Check(bosses.Count>=3,"three distinct bosses are placed in playable main chapters");
        Check(themes.Count>=7,"large maps have varied environment themes");
        Check(frameCount>=81,"campaign includes at least eighty-one distinct story frames");
        Check(requiredTypes.Contains("delivery")&&requiredTypes.Contains("sequence")&&requiredTypes.Contains("repair")&&requiredTypes.Contains("circuit"),"the four new gameplay mechanics are present in required playable quests");
        foreach(EnemyLore lore in Catalog.Enemies)Check(lore.Motivation.Length>20&&lore.Look.Length>20&&lore.Advice.Length>20,"enemy lore explains identity purpose appearance and counterplay: "+lore.Name);
    }
    private static void TestTimeStatesAndSecret()
    {
        SaveData save=new SaveData();save.Unlocked=8;GameModel m=new GameModel(save,55);m.StartStage(0);
        Check(m.State==GameState.Cutscene,"chapter starts with pixel story state");
        for(int i=0;i<100;i++)m.Update(.05f,new InputState());Check(m.Time==0,"cutscenes exclude active gameplay duration");
        m.AdvanceCutscene(true);m.Invulnerable=100000;m.Update(.05f,new InputState());float t=m.Time;
        m.TogglePause();for(int i=0;i<100;i++)m.Update(.05f,new InputState());Check(m.Time==t,"pause excludes active gameplay duration");
        m.ToggleJournal();for(int i=0;i<100;i++)m.Update(.05f,new InputState());Check(m.Time==t,"quest journal excludes active gameplay duration");
        m.ToggleJournal();m.TogglePause();
        foreach(Quest q in m.Quests)if(!q.Optional){q.Current=q.Target;q.Done=true;}m.Act=3;
        m.Time=314;Check(!m.ReadyToExit(),"all tasks completed still cannot bypass the five minute event");
        m.Time=315.1f;Check(m.ReadyToExit(),"chapter becomes finishable after tasks and active minimum");
        m.X=m.ExitX;m.Y=m.ExitY;m.Interact();Check(m.State==GameState.Cutscene&&m.Save.Completed[0],"exit commits progress before the chapter outro");
        m.AdvanceCutscene(true);Check(m.State==GameState.Results,"chapter outro advances to results");
        m=new GameModel(save,3);m.StartStage(4);m.AdvanceCutscene(true);WorldItem door=null;foreach(WorldItem i in m.Items)if(i.Kind=="purple-door")door=i;
        Check(door!=null,"Augusta contains the secret physical door");
        m.X=door.X;m.Y=door.Y;m.Interact();Check(!save.SecretUnlocked,"door stays closed without the three optional memories");
        save.QuestFlags.Add("masp.vinyl");save.QuestFlags.Add("galeria.zine");save.QuestFlags.Add("augusta.invite");
        Check(!save.SecretUnlocked,"quest flags alone do not silently unlock the secret chapter");
        m.Interact();Check(save.SecretUnlocked,"three memories and door interaction unlock Madame Sata");
        m.StartStage(8);Check(m.Stage==8&&m.State==GameState.Cutscene,"unlocked Madame Sata is a playable chapter with story");
        SaveData blocked=new SaveData();GameModel locked=new GameModel(blocked,1);locked.StartStage(8);Check(locked.State==GameState.Title,"secret chapter cannot launch before unlock");
    }
    private static void TestExplicitInteractionFeedback()
    {
        GameModel m=New(0);m.Obstacles.Clear();m.Npcs.Clear();m.Items.Clear();m.Enemies.Clear();m.Sounds.Clear();
        Quest collect=null;foreach(Quest q in m.Quests)if(q.Active&&q.Type=="collect"){collect=q;break;}
        if(collect==null)throw new Exception("fixture requires an active collect objective");
        m.Items.Add(new WorldItem{Id="qa-prompt",Kind="case",Name="Case de teste",QuestId=collect.Id,X=m.X+50,Y=m.Y,Act=1,Active=true});
        m.Update(.02f,new InputState());
        Check(m.InteractionPrompt.Contains("[F]")&&m.PromptShake>0&&m.Sounds.Contains("prompt"),"nearby interaction explicitly names F and triggers audible and motion feedback");
        m.Sounds.Clear();m.Update(.02f,new InputState());Check(!m.Sounds.Contains("prompt"),"standing near the same interaction does not repeat the hint sound every frame");
        m.Interact();Check(m.Items[0].Collected&&collect.Current>0,"pressing F works at the exact distance where the prompt was offered");
    }
    private static GameModel MechanicFixture(string type,int target)
    {
        GameModel m=New(0);m.Obstacles.Clear();m.Npcs.Clear();m.Items.Clear();m.Enemies.Clear();m.Quests.Clear();m.Sounds.Clear();
        m.X=200;m.Y=200;m.Time=0;m.Act=1;
        m.Quests.Add(new Quest{Id="qa.main",Type=type,Name="Teste de regra",Target=target,Act=1,Active=true,Required=true});
        return m;
    }
    private static void AddFixtureItem(GameModel m,string id,string kind,float x,float y)
    {m.Items.Add(new WorldItem{Id=id,Kind=kind,Name=id,QuestId="qa.main",X=x,Y=y,Act=1,Active=true});}
    private static void StepRule(GameModel m,float seconds,bool held)
    {
        for(int i=0;i<(int)Math.Ceiling(seconds/.05f);i++)
        {m.Enemies.Clear();m.Bullets.Clear();m.Update(.05f,new InputState{InteractHeld=held});}
    }
    private static void TestDeliveryMechanic()
    {
        GameModel m=MechanicFixture("delivery",2);Quest q=m.Quests[0];
        AddFixtureItem(m,"cargo.a","cargo",200,200);AddFixtureItem(m,"cargo.b","cargo",300,200);
        m.Npcs.Add(new Npc{Id="receiver",Name="Responsável",Role="delivery",QuestId=q.Id,X=1100,Y=600,Active=true});
        m.Quests.Add(new Quest{Id="qa.other",Type="delivery",Name="Outra entrega",Target=1,Act=1,Active=true,Optional=true});
        m.Npcs.Add(new Npc{Id="wrong",Name="Outro responsável",Role="delivery",QuestId="qa.other",X=900,Y=600,Active=true});
        m.X=100;m.Y=100;m.Update(.05f,new InputState{MoveX=1});float normalMove=m.X-100;
        m.X=200;m.Y=200;m.Interact();
        Check(m.Carrying&&m.CarriedItem.Id=="cargo.a"&&q.Current==0,"delivery pickup carries one physical volume without awarding delivery progress");
        Check(m.DeliveryTarget!=null&&m.DeliveryTarget.Id=="receiver"&&m.FocusX==1100,"carried cargo points to its matching handoff recipient");
        m.X=300;m.Y=200;m.Interact();Check(m.CarriedItem.Id=="cargo.a"&&!m.Items[1].Collected,"a second cargo cannot be collected while already carrying one");
        m.X=200;m.Y=300;m.Update(.05f,new InputState{MoveX=1});float loadedMove=m.X-200;
        Check(Math.Abs(loadedMove/normalMove-.75f)<.001f,"carrying cargo applies seventy-five percent movement speed");
        m.Dash(1,0);Check(m.DashCooldown==0,"dash cannot start while carrying equipment");
        int shots=m.TotalShots;m.Update(.02f,new InputState{Firing=true});m.Pulse();
        Check(m.TotalShots==shots&&m.PulseCooldown==0,"carrying occupies the hands and prevents both firing and pulse");
        Quest occupiedRepair=new Quest{Id="qa.repair",Type="repair",Target=1,Act=1,Active=true,Optional=true};m.Quests.Add(occupiedRepair);
        m.Npcs.Add(new Npc{Id="occupied.repair",Name="Mesa de retorno",Role="repair",QuestId=occupiedRepair.Id,X=700,Y=600,Active=true});
        m.X=700;m.Y=600;StepRule(m,.3f,true);Check(occupiedRepair.Current==0&&m.RepairProgress==0,"carried equipment prevents simultaneous held repair work");
        Quest occupiedRhythm=new Quest{Id="qa.rhythm",Type="rhythm",Target=8,Act=1,Active=true,Optional=true};m.Quests.Add(occupiedRhythm);
        m.Npcs.Add(new Npc{Id="occupied.rhythm",Name="Roda de som",Role="rhythm",QuestId=occupiedRhythm.Id,X=700,Y=800,Active=true});
        m.X=700;m.Y=800;m.Interact();Check(!m.RhythmMode&&m.Carrying,"carried equipment must be put down before starting a rhythm activity");
        m.X=900;m.Y=600;m.Interact();Check(m.Carrying&&q.Current==0,"wrong recipient cannot consume or advance carried cargo");
        m.X=1100;m.Y=600;m.Update(.01f,new InputState());Check(m.Carrying&&q.Current==0,"standing at the recipient does not auto-complete the delivery");
        m.Interact();Check(!m.Carrying&&q.Current==1,"F handoff to the right recipient advances exactly one delivery");
        m.Interact();Check(q.Current==1,"repeating F without cargo cannot duplicate delivery progress");
        m.X=300;m.Y=200;m.Interact();m.X=600;m.Y=700;m.Interact();
        Check(!m.Carrying&&!m.Items[1].Collected&&m.Items[1].Active&&q.Current==1,"cargo can be put down without loss or false completion");
        shots=m.TotalShots;m.Update(.02f,new InputState{Firing=true});m.Pulse();Check(m.TotalShots>shots&&m.PulseCooldown>0,"putting cargo down restores combat actions");
        m.Interact();m.X=1100;m.Y=600;m.Interact();Check(q.Done&&q.Current==2&&!m.Carrying,"retrieved cargo can be handed off to finish the delivery quest");
    }
    private static void TestSequenceAndCircuit()
    {
        GameModel m=MechanicFixture("sequence",3);Quest q=m.Quests[0];
        AddFixtureItem(m,"sequence.0","switch0",400,400);AddFixtureItem(m,"sequence.1","switch1",800,400);AddFixtureItem(m,"sequence.2","switch2",600,400);
        m.X=600;m.Y=400;m.Interact();Check(q.Current==0&&!q.Done,"sequence refuses RAIO before SOL");
        m.X=400;m.Interact();m.Update(.01f,new InputState());Check(q.Current==1&&m.FocusX==600,"sequence progress and objective arrow move from SOL to RAIO");
        m.Interact();Check(q.Current==0&&!q.Done,"repeating a completed sequence step resets rather than grants free progress");
        m.Interact();m.X=600;m.Interact();m.Update(.01f,new InputState());Check(q.Current==2&&m.FocusX==800,"sequence points to LUA after SOL then RAIO");
        m.X=800;m.Interact();Check(q.Done&&q.Current==3,"SOL RAIO LUA completes the ordered sequence");
        m=MechanicFixture("circuit",3);q=m.Quests[0];
        AddFixtureItem(m,"route.1","checkpoint",400,400);AddFixtureItem(m,"route.2","checkpoint",600,400);AddFixtureItem(m,"route.3","checkpoint",800,400);
        m.X=800;m.Y=400;m.Update(.01f,new InputState());m.Interact();
        Check(q.Current==0&&!m.Items[2].Collected,"a circuit checkpoint visited out of order is not consumed even with F");
        m.X=400;m.Update(.01f,new InputState());Check(q.Current==1&&m.Items[0].Collected&&m.FocusX==600,"ordered circuit advances by proximity and points to the next checkpoint");
        m.Update(.01f,new InputState());Check(q.Current==1,"remaining at a checkpoint does not count repeated visits");
        m.X=642;m.Update(.01f,new InputState());m.Interact();Check(q.Current==1,"F outside the proximity threshold cannot bypass the circuit route");
        m.X=635;m.Update(.01f,new InputState());m.X=800;m.Update(.01f,new InputState());Check(q.Done&&q.Current==3,"all ordered proximity checkpoints finish the circuit");
    }
    private static void TestRepairAndDefense()
    {
        GameModel m=MechanicFixture("repair",2);Quest q=m.Quests[0];
        m.Npcs.Add(new Npc{Id="repair.a",Name="Mesa de áudio",Role="repair",QuestId=q.Id,X=500,Y=500,Active=true});
        m.Npcs.Add(new Npc{Id="repair.b",Name="Retorno de palco",Role="repair",QuestId=q.Id,X=800,Y=500,Active=true});
        m.X=500;m.Y=500;m.Interact();StepRule(m,.2f,false);Check(q.Current==0,"a single F tap does not instantly repair equipment");
        StepRule(m,1.0f,true);float partial=m.RepairProgress;Check(partial>.9f&&partial<1.2f&&q.Current==0,"repair requires held interaction time rather than a collection click");
        StepRule(m,.5f,false);Check(Math.Abs(m.RepairProgress-partial)<.01f&&q.Current==0,"releasing F pauses partial repair progress");
        m.X=200;m.Y=200;StepRule(m,.5f,true);Check(m.RepairTargetId==""&&m.RepairProgress==0&&q.Current==0,"holding F far away does not repair or leave stale progress UI");
        m.X=500;m.Y=500;m.Sounds.Clear();StepRule(m,1.55f,true);
        Check(q.Current==1&&m.Npcs[0].Done&&m.FocusX==800,"repair resumes its stored progress and points to the next unfinished equipment");
        StepRule(m,.8f,true);Check(q.Current==1,"completed equipment cannot be repaired repeatedly for progress");
        m.X=800;m.Update(.01f,new InputState());m.Sounds.Clear();StepRule(m,2.40f,true);Check(q.Current==1&&!q.Done,"second equipment needs its own full repair duration");
        Check(!m.Sounds.Contains("prompt"),"changing repair percentages does not retrigger the interaction hint sound");
        StepRule(m,.15f,true);Check(q.Done&&q.Current==2,"two complete held repairs finish the quest");
        m=MechanicFixture("defend",100);q=m.Quests[0];q.Duration=10;
        m.Npcs.Add(new Npc{Id="protected",Name="Ponto da produção",Role="defend",QuestId=q.Id,X=500,Y=500,Active=true});
        m.X=800;m.Y=500;m.Update(.05f,new InputState());Check(q.Elapsed==0&&m.DefensePaused&&m.DefensePauseReason.Length>0,"defense time is paused and explained when the player is too far away");
        m.X=600;m.Update(.05f,new InputState());float elapsed=q.Elapsed;Check(elapsed>0&&!m.DefensePaused,"nearby uncontested defense advances its active timer");
        m.Enemies.Add(new Enemy{Kind=0,X=540,Y=500,HP=100,MaxHP=100,Radius=11,Speed=0,Cooldown=100});
        m.Update(.05f,new InputState());Check(q.Elapsed==elapsed&&m.DefensePaused,"sabotage within ninety pixels pauses defense rather than giving passive completion");
        m.Enemies.Clear();m.RhythmMode=true;m.Update(.05f,new InputState());Check(q.Elapsed==elapsed&&m.DefensePaused,"rhythm activity cannot simultaneously farm the defense timer");
        m.RhythmMode=false;m.Update(.05f,new InputState());Check(q.Elapsed>elapsed&&!m.DefensePaused,"clearing the threat resumes active defense");
    }
    public static int Main()
    {
        try{TestCatalogAndNavigation();TestTimeStatesAndSecret();TestExplicitInteractionFeedback();TestDeliveryMechanic();TestSequenceAndCircuit();TestRepairAndDefense();Console.WriteLine("V4 INTEGRATION TESTS: "+checks+" passed");return 0;}
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

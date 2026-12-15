using System;
using System.Collections.Generic;
using System.Drawing;

namespace SuplaSP
{
    public enum GameState { Title,Select,Playing,Pause,Journal,Results,Defeat,Victory,Credits,Settings,Cutscene,Bestiary }
    public sealed class InputState { public float MoveX,MoveY,AimX=300,AimY=150;public bool Firing,InteractHeld; }
    public sealed class Enemy
    {
        public float X,Y,HP,MaxHP,Radius,Speed,Angle,Cooldown,Slow,Phase;
        public int Kind,BossId=-1,BossPhase=1,AttackPattern;
        public string Id="",Name="",AttackName="";
        public float Telegraph,TelegraphTime,TelegraphX,TelegraphY,TelegraphRadius,PhaseTime;
        public bool Charging,Invulnerable,Guarding;public float VulnerableTime,GuardBrokenTime;
        public float ChargeVX,ChargeVY,ChargeTime;
    }
    public sealed class Bullet { public float X,Y,VX,VY,Life,Damage;public bool Hostile; }
    public sealed class WorldItem { public float X,Y;public string Id="",Kind="",Name="",QuestId="";public int Act=1;public bool Secret,Collected,Active; }
    public sealed class Npc { public float X,Y,HP=100,GoalX,GoalY;public string Id="",Name="",Role="",Text="",QuestId="";public int Act=1;public bool Active,Done,Following; }
    public sealed class Particle { public float X,Y,VX,VY,Life,MaxLife,Size;public Color Color; }
    public sealed class Obstacle { public float X,Y,W,H;public string Kind="";public bool Solid=true; }
    public sealed class Quest
    {
        public string Id="",Name="",Description="",Reward="",Type="",Flag="",TargetId="";
        public int Current,Target=1,Act=1;public bool Optional,Secret,Done,Active,Required;
        public float Duration,Elapsed;
    }

    // World-space simulation. Catalog holds campaign content; WinForms owns only input and presentation.
    public sealed class GameModel
    {
        public static StageDefinition[] Stages { get { return Catalog.Stages; } }
        public const float InteractionRadius=65f;
        public const float RepairDuration=2.5f;
        public WorldItem CarriedItem;
        public bool Carrying { get { return CarriedItem!=null; } }
        public string CarriedQuestId { get { return CarriedItem==null?"":CarriedItem.QuestId; } }
        public Npc DeliveryTarget { get { foreach(Npc n in Npcs)if(n.Active&&n.Role=="delivery"&&n.QuestId==CarriedQuestId&&Carrying)return n;return null; } }
        public float RepairProgress;public string RepairTargetId="";
        public bool DefensePaused;public string DefensePauseReason="";
        public int ScenePage { get { return State!=GameState.Cutscene||currentScenes.Count==0?0:Math.Min(currentScenes.Count,sceneCursor+1); } }
        public int SceneCount { get { return currentScenes.Count; } }
        public SaveData Save;public Action<SaveData> Persist;
        public GameState State=GameState.Title,JournalReturn=GameState.Playing,BestiaryReturn=GameState.Title;
        public int Stage,Act=1,Score,Fans,Combo,Kills,Collected,Recruited,SwitchProgress,Stars,Attempt,TotalShots;
        public float X,Y,HP,MaxHP,Time,ActElapsed,DashCooldown,PulseCooldown,Invulnerable,Shake,PulseEffect,MessageTime;
        public float ObjectiveHP=100,EscortProgress,BeatPhase,RhythmTime,AimX=300,AimY=150;
        public int RhythmHits,RhythmMisses,RhythmBeat=-1;public bool RhythmMode,EscortStarted,BossDefeated,OptionalDone,StageEnded;
        public float WorldWidth=1440,WorldHeight=960,ExitX=1340,ExitY=480,HazardClock,DamageTaken,DefendTime;
        public int SwitchA,SwitchB,SwitchC;
        public string Message="",Dialogue="",Status="",ResultText="",InteractionPrompt="",CutsceneText="",StageTitle="";
        public float PromptTime,PromptShake,FocusX,FocusY;public int SceneFrame;
        public List<Enemy> Enemies=new List<Enemy>();public List<Bullet> Bullets=new List<Bullet>();
        public List<WorldItem> Items=new List<WorldItem>();public List<Npc> Npcs=new List<Npc>();
        public List<Particle> Particles=new List<Particle>();public List<Obstacle> Obstacles=new List<Obstacle>();
        public List<Quest> Quests=new List<Quest>();public List<string> Sounds=new List<string>();public List<string> History=new List<string>();
        private readonly Random rng;
        private float spawnClock,fireClock,dashTime,dashX,dashY,comboClock,aimAngle,promptCooldown,repairClock;
        private bool rhythmTapped,beatCue,secretThisRun;private string rhythmQuest="",lastPrompt="";
        private GameState sceneReturn=GameState.Playing;private int sceneCursor;private List<int> currentScenes=new List<int>();
        private Dictionary<string,int> switchSteps=new Dictionary<string,int>();
        private HashSet<int> spawnedBosses=new HashSet<int>();
        private Dictionary<string,float> repairAmounts=new Dictionary<string,float>();
        public GameModel(SaveData save):this(save,Environment.TickCount){}
        public GameModel(SaveData save,int seed){Save=save??new SaveData();rng=new Random(seed);}
        public void Cue(string cue){if(Sounds.Count<40)Sounds.Add(cue);}
        public void Say(string text){Message=text;MessageTime=5;}
        public void StartStage(int index)
        {
            if(index<0||index>=Stages.Length||(index==8?!Save.SecretUnlocked:index>=Save.Unlocked))return;
            Stage=index;StageDefinition d=Stages[index];StageTitle=d.Name;WorldWidth=d.Width;WorldHeight=d.Height;ExitX=d.ExitX;ExitY=d.ExitY;
            X=d.StartX;Y=d.StartY;HP=MaxHP=Save.Difficulty==0?150:110;Act=1;Time=ActElapsed=0;
            Score=Fans=Combo=Kills=Collected=Recruited=SwitchProgress=Stars=TotalShots=0;ObjectiveHP=100;EscortProgress=0;
            DashCooldown=PulseCooldown=Invulnerable=Shake=PulseEffect=DamageTaken=DefendTime=HazardClock=0;
            fireClock=dashTime=comboClock=0;spawnClock=1;repairClock=12;dashX=dashY=0;Attempt++;
            RhythmMode=EscortStarted=BossDefeated=OptionalDone=StageEnded=secretThisRun=false;
            RhythmHits=RhythmMisses=0;RhythmBeat=-1;RhythmTime=BeatPhase=0;rhythmQuest="";rhythmTapped=beatCue=false;
            SwitchA=SwitchB=SwitchC=0;Message=Dialogue=Status=ResultText=InteractionPrompt="";PromptTime=PromptShake=promptCooldown=0;lastPrompt="";
            Enemies.Clear();Bullets.Clear();Items.Clear();Npcs.Clear();Particles.Clear();Obstacles.Clear();Quests.Clear();History.Clear();Sounds.Clear();
            switchSteps.Clear();spawnedBosses.Clear();repairAmounts.Clear();readyAnnounced=false;
            CarriedItem=null;RepairProgress=0;RepairTargetId="";DefensePaused=false;DefensePauseReason="";
            foreach(QuestDefinition q in d.Quests)Quests.Add(new Quest {Id=q.Id,Name=q.Name,Description=q.Description,Reward=q.Reward,Type=q.Type,Flag=q.Flag??"",TargetId=q.TargetId??"",Act=q.Act,Target=Math.Max(1,q.Target),Optional=q.Optional,Secret=q.Secret,Required=!q.Optional,Duration=q.Duration});
            foreach(ItemDefinition i in d.Items)Items.Add(new WorldItem{Id=i.Id,Kind=i.Kind,Name=i.Name,QuestId=i.QuestId??"",X=i.X,Y=i.Y,Act=i.Act,Secret=i.Secret});
            foreach(NpcDefinition n in d.Npcs)Npcs.Add(new Npc{Id=n.Id,Name=n.Name,Role=n.Role,Text=n.Text,QuestId=n.QuestId??"",X=n.X,Y=n.Y,GoalX=n.GoalX,GoalY=n.GoalY,Act=n.Act});
            foreach(ObstacleDefinition o in d.Obstacles)Obstacles.Add(new Obstacle{X=o.X,Y=o.Y,W=o.W,H=o.H,Kind=o.Kind,Solid=o.Solid});
            ActivateAct();Cue("stage");StartCutscene(0);
        }
        private void ActivateAct()
        {
            foreach(Quest q in Quests)q.Active=!q.Done&&(q.Act==Act||q.Optional&&q.Act<=Act);
            foreach(WorldItem i in Items)i.Active=!i.Collected&&(i.Act<=Act||i.Kind=="purple-door");
            foreach(Npc n in Npcs)n.Active=n.Act<=Act;
            if(Act==3&&Stages[Stage].BossId>=0&&!spawnedBosses.Contains(Stages[Stage].BossId))
            {
                int id=Stages[Stage].BossId;AddEnemy(WorldWidth*.73f,WorldHeight*.52f,3,id);spawnedBosses.Add(id);Cue("boss");Say("A Trava-Som mandou seu chefe. Observe as marcas no chão e saia da área antes do golpe!");
            }
            FocusOnObjective();UpdateStatus();
        }
        private void StartCutscene(int act)
        {
            sceneReturn=act==4?(Stage==7||Stage==8?GameState.Victory:GameState.Results):GameState.Playing;currentScenes.Clear();
            for(int i=0;i<Stages[Stage].Scenes.Count;i++)if(Stages[Stage].Scenes[i].Act==act)currentScenes.Add(i);
            sceneCursor=0;
            if(currentScenes.Count==0){FinishCutscene();return;}
            State=GameState.Cutscene;SetSceneText();
        }
        private void SetSceneText()
        {
            SceneFrame=currentScenes[sceneCursor];SceneDefinition s=Stages[Stage].Scenes[SceneFrame];
            CutsceneText=s.Title+" | "+s.Year+" | "+s.Location+"\n"+s.Text;
        }
        public void AdvanceCutscene(bool skip)
        {
            if(State!=GameState.Cutscene)return;
            if(skip||++sceneCursor>=currentScenes.Count){FinishCutscene();return;}SetSceneText();
        }
        private void FinishCutscene(){if(sceneReturn==GameState.Playing)BeginStageGameplay();else State=sceneReturn;}
        public void BeginStageGameplay(){State=GameState.Playing;Say(Act==1?Stages[Stage].Intro:"ATO "+Act+": "+CurrentObjective());UpdatePrompt();}
        public void Update(float dt,InputState input)
        {
            if(State!=GameState.Playing||dt<=0)return;if(input==null)input=new InputState();dt=Math.Min(dt,.05f);
            Time+=dt;ActElapsed+=dt;HazardClock+=dt;fireClock-=dt;comboClock-=dt;repairClock-=dt;promptCooldown-=dt;
            if(comboClock<=0)Combo=0;MessageTime=Math.Max(0,MessageTime-dt);PromptTime=Math.Max(0,PromptTime-dt);PromptShake=Math.Max(0,PromptShake-dt);
            DashCooldown=Math.Max(0,DashCooldown-dt);PulseCooldown=Math.Max(0,PulseCooldown-dt);Invulnerable=Math.Max(0,Invulnerable-dt);
            Shake=Math.Max(0,Shake-20*dt);PulseEffect=Math.Max(0,PulseEffect-dt);UpdateParticles(dt);
            AimX=input.AimX;AimY=input.AimY;aimAngle=(float)Math.Atan2(AimY-Y,AimX-X);
            if(RhythmMode){UpdateRhythm(dt);UpdateQuests(dt);UpdatePrompt();UpdateStatus();return;}
            float mx=input.MoveX,my=input.MoveY,len=Length(mx,my);if(len>1){mx/=len;my/=len;}
            if(dashTime>0){dashTime-=dt;MovePlayer(dashX*dt,dashY*dt);Burst(X,Y,Color.Cyan,1,20);}
            else {float moveSpeed=Carrying?127.5f:170;MovePlayer(mx*moveSpeed*dt,my*moveSpeed*dt);}
            if(input.Firing&&fireClock<=0&&!Carrying){Fire();fireClock=.135f;}
            UpdateSpawning(dt);UpdateBullets(dt);if(HP<=0){Defeat("A energia acabou. Tente este capítulo novamente.");return;}if(RhythmMode){UpdateQuests(dt);return;}
            UpdateEnemies(dt);UpdateEscorts(dt);UpdateHazards();
            if(State!=GameState.Playing)return;
            if(HP<=0){Defeat("A energia acabou. Tente este capítulo novamente.");return;}
            if(ObjectiveHP<=0){Defeat("O equipamento foi danificado. Na próxima tentativa, use os reparos e afaste os sabotadores.");return;}
            UpdateRepair(dt,input.InteractHeld);UpdateQuests(dt);UpdatePrompt();UpdateStatus();
            if(HP<=0)Defeat("A energia acabou. Tente este capítulo novamente; seus desbloqueios continuam salvos.");
            if(ObjectiveHP<=0)Defeat("O equipamento foi danificado. Use os reparos e afaste os sabotadores na próxima tentativa.");
        }
        public bool CanOccupy(float x,float y,float radius)
        {
            if(x<radius+8||x>WorldWidth-radius-8||y<radius+8||y>WorldHeight-radius-8)return false;
            foreach(Obstacle o in Obstacles)if(o.Solid&&x+radius>o.X&&x-radius<o.X+o.W&&y+radius>o.Y&&y-radius<o.Y+o.H)return false;
            return true;
        }
        private void MovePlayer(float dx,float dy)
        {
            // Split long dash steps to prevent tunneling through narrow props.
            int steps=Math.Max(1,(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dy))/7));dx/=steps;dy/=steps;
            for(int i=0;i<steps;i++){if(CanOccupy(X+dx,Y,9))X+=dx;if(CanOccupy(X,Y+dy,9))Y+=dy;}
        }
        public void Dash(){Dash((float)Math.Cos(aimAngle),(float)Math.Sin(aimAngle));}
        public void Dash(float mx,float my)
        {
            if(State!=GameState.Playing)return;if(RhythmMode){RhythmTap();return;}if(Carrying){Say("Com o equipamento nos braços, vá com cuidado. Use [G] para apoiar o volume antes de correr ou tocar.");return;}if(DashCooldown>0)return;
            float len=Length(mx,my);if(len<.01f){mx=(float)Math.Cos(aimAngle);my=(float)Math.Sin(aimAngle);len=1;}
            dashX=mx/len*530;dashY=my/len*530;dashTime=.20f;DashCooldown=1.65f;Invulnerable=Math.Max(Invulnerable,.34f);Cue("dash");
        }
        public void Pulse()
        {
            if(State!=GameState.Playing||RhythmMode)return;if(Carrying){Say("Apoie o equipamento com [G] para tocar.");return;}if(PulseCooldown>0)return;
            PulseCooldown=5.5f;PulseEffect=.45f;Shake=3;Cue("pulse");Burst(X,Y,Color.Gold,34,180);
            for(int i=Enemies.Count-1;i>=0;i--)
            {
                Enemy e=Enemies[i];if(Distance(X,Y,e.X,e.Y)>145)continue;
                ApplyDamage(e,e.Kind==3?75:90);e.Slow=2.5f;e.GuardBrokenTime=2.2f;
                if(e.HP<=0){Kill(i);if(RhythmMode)break;}
            }
            for(int i=Bullets.Count-1;i>=0;i--)if(Bullets[i].Hostile&&Distance(X,Y,Bullets[i].X,Bullets[i].Y)<160)Bullets.RemoveAt(i);
        }
        private void Fire()
        {
            if(Carrying)return;
            float nx=(float)Math.Cos(aimAngle),ny=(float)Math.Sin(aimAngle);
            if(Bullets.Count<220)Bullets.Add(new Bullet{X=X+nx*15,Y=Y+ny*15,VX=nx*430,VY=ny*430,Damage=Save.Difficulty==0?34:27,Life=2.5f});
            TotalShots++;Cue("shot");
        }
        private Quest FindQuest(string id){foreach(Quest q in Quests)if(q.Id==id)return q;return null;}
        private bool QuestAllows(string id){Quest q=FindQuest(id);return q==null||q.Active&&!q.Done;}
        private void FindInteraction(out WorldItem item,out Npc npc)
        {
            item=null;npc=null;float nearest=InteractionRadius;
            foreach(WorldItem i in Items)
            {
                if(!i.Active||i.Collected||!QuestAllows(i.QuestId))continue;
                float distance=Distance(X,Y,i.X,i.Y);
                if(distance<nearest){nearest=distance;item=i;npc=null;}
            }
            foreach(Npc n in Npcs)
            {
                if(!n.Active)continue;float distance=Distance(X,Y,n.X,n.Y);
                if(distance<nearest){nearest=distance;npc=n;item=null;}
            }
        }
        public void Interact()
        {
            if(State!=GameState.Playing)return;if(RhythmMode){RhythmTap();return;}
            if(ReadyToExit()&&Distance(X,Y,ExitX,ExitY)<InteractionRadius){CompleteStage();return;}
            WorldItem item;Npc npc;FindInteraction(out item,out npc);
            if(item!=null){UseItem(item);UpdatePrompt();return;}
            if(npc!=null){Talk(npc);UpdatePrompt();return;}
            if(Carrying){DropCargo();UpdatePrompt();return;}
            if(Distance(X,Y,ExitX,ExitY)<InteractionRadius)Say("Antes de partir: "+CurrentObjective());
            else Say("Siga os marcadores do mapa. Use [F] para conversar, pegar itens e acionar painéis; [J] abre as missões.");
        }
        private void UseItem(WorldItem i)
        {
            if(i.Kind=="purple-door")
            {
                if(Save.QuestFlags.Contains("masp.vinyl")&&Save.QuestFlags.Contains("galeria.zine")&&Save.QuestFlags.Contains("augusta.invite"))
                {
                    if(!Save.SecretUnlocked){Save.SecretUnlocked=true;SaveProgress();Cue("secret");Say("A porta roxa se abriu! Madame Satã está disponível na seleção de capítulos.");History.Add("Madame Satã: capítulo secreto desbloqueado.");}
                    else Say("Madame Satã já está na seleção de capítulos. A noite não acaba aqui!");
                }
                else Say("Para abrir a porta roxa, reúna três lembranças: o vinil do MASP, o fanzine da Galeria e o convite do Hangar.");return;
            }
            Quest q=FindQuest(i.QuestId);
            if(i.Kind=="checkpoint"||q!=null&&q.Type=="circuit")
            {
                if(Distance(X,Y,i.X,i.Y)<38)VisitCheckpoint(i,q);
                else Say("Passe pelo ponto indicado na rota. A aproximação confirma sua passagem.");return;
            }
            if(i.Kind=="cargo"||q!=null&&q.Type=="delivery")
            {
                if(Carrying){Say("Você já está levando "+CarriedItem.Name+". Entregue esse volume ou use [G] para apoiá-lo antes de pegar outro.");return;}
                if(q==null||!q.Active||q.Done)return;
                CarriedItem=i;i.Collected=true;i.Active=false;dashTime=0;Cue("pickup");
                Npc destination=DeliveryTarget;
                Say("Levando "+i.Name+". "+(destination==null?"Procure o responsável pela entrega.":"Entregue para "+destination.Name+" usando [F].")+" [G] apoia o volume no chão.");FocusOnObjective();return;
            }
            if(i.Kind.StartsWith("switch"))
            {
                int id;int.TryParse(i.Kind.Substring(6),out id);int step=switchSteps.ContainsKey(i.QuestId)?switchSteps[i.QuestId]:0;int[] order={0,2,1};
                if(step>=3){Say("A sequência já está completa.");return;}
                if(id==order[step]){step++;switchSteps[i.QuestId]=step;SwitchProgress=step;if(id==0)SwitchA=1;if(id==1)SwitchB=1;if(id==2)SwitchC=1;SetProgress(q,step);Cue("switch");Say("Painel "+i.Name+" ligado. "+step+"/3");}
                else{switchSteps[i.QuestId]=0;SwitchProgress=SwitchA=SwitchB=SwitchC=0;if(q!=null)q.Current=0;Cue("hit");AddEnemy(X+130,Y,1,-1);Say("Deu curto! Comece de novo: SOL, depois RAIO e, por último, LUA.");}return;
            }
            if(i.Kind=="rhythm"){BeginRhythm(i.QuestId);return;}
            i.Collected=true;i.Active=false;Cue("pickup");Burst(i.X,i.Y,Color.Gold,15,100);
            if(i.Kind=="heal"){HP=Math.Min(MaxHP,HP+38);Say("Uma água e uma pausa rápida: +38 de energia.");return;}
            if(i.Kind=="repair"){ObjectiveHP=Math.Min(100,ObjectiveHP+30);foreach(Npc n in Npcs)if(n.Role=="escort")n.HP=Math.Min(100,n.HP+25);Cue("repair");Say("Cabos e fita resolveram: o equipamento recuperou 30 de integridade.");return;}
            Collected++;Score+=70;Fans+=2;if(i.Secret){secretThisRun=true;Save.Secrets[Stage]=true;}
            if(q!=null&&q.Active)SetProgress(q,q.Current+1);
            Say("Você pegou: "+i.Name+(q==null?".":" ("+q.Current+"/"+q.Target+")."));
        }
        private void Talk(Npc n)
        {
            Dialogue=n.Name+": "+n.Text;Say(Dialogue);Quest q=FindQuest(n.QuestId);
            if(q!=null&&(!q.Active||q.Done))return;
            if(n.Role=="delivery")
            {
                if(!Carrying){Say(n.Name+": traga um dos volumes marcados no mapa. Recebo um de cada vez.");return;}
                if(CarriedQuestId!=n.QuestId){Say(n.Name+": esse volume está destinado a outra pessoa. Confira o marcador no mapa.");return;}
                string delivered=CarriedItem.Name;CarriedItem=null;Collected++;Score+=70;Fans+=2;
                SetProgress(q,q.Current+1);Cue("pickup");Say("Entrega confirmada: "+delivered+" com "+n.Name+". "+q.Current+"/"+q.Target+" entregas.");FocusOnObjective();return;
            }
            if(n.Role=="repair")
            {
                if(Carrying){Say("Apoie o equipamento com [G] antes de fazer o reparo.");return;}
                Say(n.Done?n.Name+": este reparo já está pronto.":"Segure [F] ou [E] ao lado de "+n.Name+" para concluir o reparo. Você pode fazer uma pausa e continuar depois.");return;
            }
            if(n.Role=="escort")
            {
                n.Following=true;EscortStarted=true;Cue("quest");Say(n.Name+" está a caminho. Acompanhe de perto e mantenha o trajeto livre.");return;
            }
            if(n.Role=="rhythm"){BeginRhythm(n.QuestId);return;}
            if(n.Role=="defend"){FocusX=n.X;FocusY=n.Y;Say(n.Name+": fique por perto, afaste os sabotadores e procure as caixas de reparo quando precisar.");return;}
            if(q!=null&&q.Type=="interact"&&!n.Done){n.Done=true;Recruited++;SetProgress(q,q.Current+1);Cue("quest");}
        }
        private void SetProgress(Quest q,int value)
        {
            if(q==null||q.Done)return;q.Current=Math.Min(q.Target,value);
            if(q.Current<q.Target)return;q.Done=true;q.Active=false;Score+=q.Optional?220:150;Fans+=q.Optional?20:12;Cue("quest");
            History.Add(q.Name+" — "+q.Reward);Say("MISSÃO CONCLUÍDA: "+q.Name+" | "+q.Reward);PromptTime=2;PromptShake=.7f;
            if(q.Optional)OptionalDone=true;if(q.Secret)secretThisRun=true;
            if(!String.IsNullOrEmpty(q.Flag)&&!Save.QuestFlags.Contains(q.Flag)){Save.QuestFlags.Add(q.Flag);SaveProgress();}
            FocusOnObjective();
        }
        public void DropCargo()
        {
            if(State!=GameState.Playing||RhythmMode||!Carrying)return;WorldItem item=CarriedItem;CarriedItem=null;
            item.X=X;item.Y=Y;item.Collected=false;item.Active=true;
            Say("Volume apoiado: "+item.Name+". Use [F] para pegar novamente.");FocusOnObjective();
        }
        private void UpdateRepair(float dt,bool held)
        {
            RepairTargetId="";RepairProgress=0;if(RhythmMode||Carrying)return;
            WorldItem item;Npc npc;FindInteraction(out item,out npc);
            if(npc==null||npc.Role!="repair"||npc.Done)return;Quest q=FindQuest(npc.QuestId);
            if(q==null||!q.Active||q.Done||q.Type!="repair")return;
            RepairTargetId=npc.Id;
            float amount=repairAmounts.ContainsKey(npc.Id)?repairAmounts[npc.Id]:0;RepairProgress=amount;
            if(!held)return;
            amount=Math.Min(RepairDuration,amount+dt);repairAmounts[npc.Id]=amount;RepairProgress=amount;
            if(amount+0.0001f<RepairDuration)return;
            npc.Done=true;SetProgress(q,q.Current+1);Cue("repair");
            Say(npc.Name+": reparo concluído. "+q.Current+"/"+q.Target+" pontos prontos.");
        }
        private void VisitCheckpoint(WorldItem item,Quest q)
        {
            if(q==null||!q.Active||q.Done||q.Type!="circuit")return;
            int dot=item.Id.LastIndexOf('.'),number;
            if(dot<0||!Int32.TryParse(item.Id.Substring(dot+1),out number)||number!=q.Current+1)return;
            item.Collected=true;item.Active=false;SetProgress(q,q.Current+1);Cue("quest");
            Say(q.Done?"Percurso conferido. Todos os pontos foram visitados.":"Ponto "+number+" confirmado. Siga para o ponto "+(number+1)+".");FocusOnObjective();
        }
        private Npc DefenseTarget(Quest q)
        {
            foreach(Npc npc in Npcs)if(npc.Active&&npc.Role=="defend"&&(npc.QuestId==q.Id||!String.IsNullOrEmpty(q.TargetId)&&npc.Id==q.TargetId))return npc;
            return null;
        }
        private void UpdateQuests(float dt)
        {
            if(State!=GameState.Playing)return;DefensePaused=false;DefensePauseReason="";
            foreach(Quest q in Quests)
            {
                if(!q.Active||q.Done)continue;
                if(q.Type=="defend")
                {
                    Npc point=DefenseTarget(q);string paused="";
                    if(RhythmMode)paused="A proteção continua depois do refrão.";
                    else if(point==null)paused="Localize o ponto que precisa de proteção.";
                    else if(Distance(X,Y,point.X,point.Y)>220)paused="Volte para o ponto marcado: "+point.Name+".";
                    else foreach(Enemy enemy in Enemies)if(Distance(enemy.X,enemy.Y,point.X,point.Y)<=90){paused="Afaste os rivais do ponto marcado para continuar.";break;}
                    if(paused!=""){DefensePaused=true;DefensePauseReason=paused;continue;}
                    q.Elapsed+=dt;float duration=q.Duration>0?q.Duration:q.Target;
                    SetProgress(q,(int)Math.Min(q.Target,q.Elapsed/duration*q.Target));DefendTime=q.Elapsed;continue;
                }
                if(RhythmMode&&q.Type=="survive")continue;q.Elapsed+=dt;
                if(q.Type=="survive")
                {float duration=q.Duration>0?q.Duration:q.Target;SetProgress(q,(int)Math.Min(q.Target,q.Elapsed/duration*q.Target));DefendTime=q.Elapsed;}
                if(q.Type=="explore"||q.Type=="circuit")
                {
                    foreach(WorldItem item in Items)
                    {
                        if(!item.Active||item.Collected||item.QuestId!=q.Id||Distance(X,Y,item.X,item.Y)>=38)continue;
                        if(q.Type=="circuit")VisitCheckpoint(item,q);
                        else {item.Collected=true;item.Active=false;SetProgress(q,q.Current+1);Cue("quest");}
                    }
                }
                if(q.Type=="timed"&&q.Duration>0&&q.Elapsed>q.Duration){q.Active=false;History.Add("Prazo encerrado: "+q.Name);}
            }
            bool mandatory=true;foreach(Quest q in Quests)if(!q.Optional&&q.Act==Act&&!q.Done)mandatory=false;
            float gate=Stages[Stage].MinSeconds/3f*Act;
            if(mandatory&&Time+0.001f>=gate&&Act<3)
            {
                Act++;ActElapsed=0;ObjectiveHP=Math.Max(ObjectiveHP,75);Enemies.RemoveAll(delegate(Enemy e){return e.Kind!=3;});Bullets.Clear();
                ActivateAct();Cue("act");PromptTime=3;PromptShake=.9f;StartCutscene(Act);return;
            }
            if(mandatory&&Act==3&&Time>=Stages[Stage].MinSeconds&&Stage==7&&!RhythmMode&&AllRequiredDone())
                SayOnceReady();
        }
        private bool readyAnnounced;
        private void SayOnceReady(){if(readyAnnounced)return;readyAnnounced=true;Say("O festival está pronto! Vá até a saída indicada no mapa para encerrar o show.");}
        private bool AllRequiredDone(){foreach(Quest q in Quests)if(!q.Optional&&!q.Done)return false;return true;}
        public bool ReadyToExit(){return Act==3&&Time+0.001f>=Stages[Stage].MinSeconds&&AllRequiredDone()&&!RhythmMode;}
        private void UpdateSpawning(float dt)
        {
            spawnClock-=dt;if(spawnClock>0||Enemies.Count>=22||RhythmMode)return;
            spawnClock=(Save.Difficulty==0?3.8f:Save.Difficulty==2?2.2f:3.0f)/(Act==3?1.25f:1);
            float angle=Random(0,6.283185f),distance=Random(320,430);float x=Clamp(X+(float)Math.Cos(angle)*distance,28,WorldWidth-28),y=Clamp(Y+(float)Math.Sin(angle)*distance,28,WorldHeight-28);
            for(int i=0;i<12&&!CanOccupy(x,y,12);i++){angle+=.55f;x=Clamp(X+(float)Math.Cos(angle)*distance,28,WorldWidth-28);y=Clamp(Y+(float)Math.Sin(angle)*distance,28,WorldHeight-28);}
            if(CanOccupy(x,y,12))AddEnemy(x,y,Act==1?rng.Next(2):rng.Next(3),-1);
            if(repairClock<=0)
            {
                repairClock=22;
                Items.RemoveAll(delegate(WorldItem item){return item.Collected&&(item.Id.StartsWith("drop")||item.Id.StartsWith("supply"));});
                if(DynamicItemCount()<120&&Items.Count<180)Items.Add(new WorldItem{Id="supply"+Time,Kind=ObjectiveHP<65?"repair":"heal",Name="Suprimento da equipe",X=Clamp(X+Random(-100,100),25,WorldWidth-25),Y=Clamp(Y+Random(-100,100),25,WorldHeight-25),Act=Act,Active=true});
                if(Items.Count>180)Items.RemoveAll(delegate(WorldItem item){return item.Collected&&item.Id.StartsWith("drop");});
            }
        }
        private void AddEnemy(float x,float y,int kind,int bossId)
        {
            if(Enemies.Count>=26)return;float scale=Save.Difficulty==0?.78f:Save.Difficulty==2?1.2f:1;
            float hp=kind==3?(bossId==2?3600:bossId==1?2800:2400):kind==1?110:kind==2?75:58;
            Enemy e=new Enemy{X=Clamp(x,25,WorldWidth-25),Y=Clamp(y,25,WorldHeight-25),Kind=kind,BossId=bossId,Radius=kind==3?25:kind==1?15:11,HP=hp*scale,MaxHP=hp*scale,Speed=(kind==3?40:kind==1?43:kind==2?48:68)*scale,Cooldown=kind==3?2:1,Phase=Random(0,6),Id=kind==3?"boss"+bossId:"trava"+kind,Name=kind==3?(bossId==0?"Rei do Chiado":bossId==1?"Dono da Lista":"Maestro do Silêncio"):kind==0?"Roadie da Trava-Som":kind==1?"Segurança da lista":"Técnico de chiado"};
            if(!CanOccupy(e.X,e.Y,e.Radius)){e.X=X+120;e.Y=Y;for(int i=0;i<20&&!CanOccupy(e.X,e.Y,e.Radius);i++){e.X=Clamp(X+Random(-220,220),30,WorldWidth-30);e.Y=Clamp(Y+Random(-220,220),30,WorldHeight-30);}}
            Enemies.Add(e);
        }
        private void UpdateEnemies(float dt)
        {
            for(int i=Enemies.Count-1;i>=0;i--)
            {
                Enemy e=Enemies[i];e.Cooldown-=dt;e.Slow=Math.Max(0,e.Slow-dt);e.PhaseTime+=dt;e.GuardBrokenTime=Math.Max(0,e.GuardBrokenTime-dt);e.Guarding=e.Kind==1&&e.GuardBrokenTime<=0;
                if(e.Kind==3){UpdateBoss(e,dt);continue;}
                float tx=X,ty=Y;Npc objective=null;
                foreach(Npc n in Npcs)if(n.Active&&!n.Done&&(n.Role=="defend"||n.Following)&&QuestAllows(n.QuestId)&&i%3==0){objective=n;tx=n.X;ty=n.Y;break;}
                float distance=Distance(tx,ty,e.X,e.Y);e.Angle=(float)Math.Atan2(ty-e.Y,tx-e.X);
                if(e.Kind==1&&e.ChargeTime>0)
                {
                    e.ChargeTime-=dt;MoveEnemy(e,e.ChargeVX*dt,e.ChargeVY*dt);
                    if(Distance(X,Y,e.X,e.Y)<e.Radius+14)DamagePlayer(10);
                    if(e.ChargeTime<=0){e.Charging=false;e.GuardBrokenTime=1.5f;}continue;
                }
                if(e.Telegraph>0)
                {
                    e.Telegraph=Math.Max(0,e.Telegraph-dt);e.TelegraphTime=e.Telegraph;
                    if(e.Telegraph<=0)
                    {
                        float attackAngle=(float)Math.Atan2(e.TelegraphY-e.Y,e.TelegraphX-e.X);
                        if(e.Kind==1){e.ChargeVX=(float)Math.Cos(attackAngle)*290;e.ChargeVY=(float)Math.Sin(attackAngle)*290;e.ChargeTime=.38f;e.Charging=true;}
                        else EnemyShot(e,attackAngle,185,7);
                    }
                    continue;
                }
                if(e.Kind==1&&distance<180&&distance>55&&e.Cooldown<=0)
                {e.Telegraph=e.TelegraphTime=.65f;e.TelegraphX=tx;e.TelegraphY=ty;e.TelegraphRadius=32;e.AttackName="INVESTIDA DA PRANCHETA";e.Cooldown=4;continue;}
                if(e.Kind==2&&distance<320&&e.Cooldown<=0)
                {e.Telegraph=e.TelegraphTime=.7f;e.TelegraphX=tx;e.TelegraphY=ty;e.TelegraphRadius=30;e.AttackName="TESTE DE CHIADO";e.Cooldown=2.8f;continue;}
                if(distance>(e.Kind==2?190:e.Radius+15))MoveEnemy(e,(float)Math.Cos(e.Angle)*e.Speed*(e.Slow>0?.4f:1)*dt,(float)Math.Sin(e.Angle)*e.Speed*(e.Slow>0?.4f:1)*dt);
                if(distance<e.Radius+24&&e.Cooldown<=0)
                {
                    e.Cooldown=1.3f;
                    if(objective!=null){if(objective.Role=="defend")ObjectiveHP-=2;else{objective.HP-=2.5f;ObjectiveHP=Math.Min(ObjectiveHP,objective.HP);}Burst(tx,ty,Color.Orange,6,40);}
                    else DamagePlayer(e.Kind==1?9:6);
                }
            }
        }
        private void MoveEnemy(Enemy e,float dx,float dy)
        {
            if(CanOccupy(e.X+dx,e.Y,e.Radius*.7f))e.X+=dx;else
            {float sign=e.Y<Y?1:-1;if(CanOccupy(e.X,e.Y+sign*Math.Abs(dx),e.Radius*.7f))e.Y+=sign*Math.Abs(dx);}
            if(CanOccupy(e.X,e.Y+dy,e.Radius*.7f))e.Y+=dy;else
            {float sign=e.X<X?1:-1;if(CanOccupy(e.X+sign*Math.Abs(dy),e.Y,e.Radius*.7f))e.X+=sign*Math.Abs(dy);}
        }
        private void UpdateBoss(Enemy e,float dt)
        {
            int phase=e.HP>e.MaxHP*.67f?1:e.HP>e.MaxHP*.34f?2:3;
            if(phase>e.BossPhase){e.BossPhase=phase;e.Cooldown=.6f;e.Invulnerable=true;e.PhaseTime=0;Cue("bossphase");Say(e.Name+" — FASE "+phase+"! "+(phase==2?"Agora ele combina ataques. Observe as marcas e aproveite as aberturas.":"Última fase: desvie dos golpes e responda nas aberturas!"));}
            e.VulnerableTime=Math.Max(0,e.VulnerableTime-dt);
            e.Invulnerable=e.PhaseTime<.8f||(e.BossId!=2&&e.VulnerableTime<=0);e.Guarding=e.Invulnerable;
            e.Angle=(float)Math.Atan2(Y-e.Y,X-e.X);
            if(e.ChargeTime>0){e.ChargeTime-=dt;if(e.ChargeTime<=0)e.Charging=false;MoveEnemy(e,e.ChargeVX*dt,e.ChargeVY*dt);if(Distance(X,Y,e.X,e.Y)<e.Radius+14)DamagePlayer(18);return;}
            if(e.Telegraph>0)
            {
                e.Telegraph=Math.Max(0,e.Telegraph-dt);e.TelegraphTime=e.Telegraph;
                if(e.Telegraph<=0)ExecuteBossAttack(e);return;
            }
            float distance=Distance(X,Y,e.X,e.Y);if(distance>220)MoveEnemy(e,(float)Math.Cos(e.Angle)*e.Speed*dt,(float)Math.Sin(e.Angle)*e.Speed*dt);
            if(distance<45)DamagePlayer(11);
            if(e.Cooldown>0)return;
            if(e.BossId==1&&e.BossPhase==1)e.AttackPattern=e.AttackPattern==2?0:2;
            else e.AttackPattern=(e.AttackPattern+1)%(e.BossPhase==1?2:3);
            e.Telegraph=e.TelegraphTime=e.BossPhase==3?.75f:e.BossId==1?.95f:1.15f;
            e.TelegraphX=X;e.TelegraphY=Y;e.TelegraphRadius=e.AttackPattern==0?72:e.AttackPattern==1?105:135;
            e.AttackName=e.AttackPattern==0?"ATENÇÃO AO CHÃO":e.AttackPattern==1?"ONDA DE CHIADO":e.BossId==0?"PAREDE DE CHIADO":"ABRAM CAMINHO";Cue("prompt");
        }
        private void ExecuteBossAttack(Enemy e)
        {
            e.Cooldown=3.2f-e.BossPhase*.55f;
            e.VulnerableTime=e.BossId==1?(e.AttackPattern==2?2.4f:.65f):1.45f;
            if(e.AttackPattern==0)
            {
                if(Distance(X,Y,e.TelegraphX,e.TelegraphY)<e.TelegraphRadius)DamagePlayer(18);
                Burst(e.TelegraphX,e.TelegraphY,Color.FromArgb(255,100,140),30,150);
                if(e.BossPhase>=2)for(int n=0;n<e.BossPhase*4;n++)EnemyShot(e,n*6.283185f/(e.BossPhase*4),175+e.BossPhase*25,8);
            }
            else if(e.AttackPattern==1)
            {
                float fanAngle=(float)Math.Atan2(e.TelegraphY-e.Y,e.TelegraphX-e.X);
                int count=5+e.BossPhase*2;for(int n=0;n<count;n++)EnemyShot(e,fanAngle+(n-(count-1)*.5f)*.14f,170+e.BossPhase*25,8);
                if(e.BossId==0&&e.BossPhase>=2&&Enemies.Count<18){AddEnemy(e.X-60,e.Y,2,-1);AddEnemy(e.X+60,e.Y,0,-1);}
            }
            else if(e.BossId==0)
            {
                // Four crossed channels create moving gaps instead of another charge.
                for(int n=0;n<4;n++)for(int offset=-1;offset<=1;offset++)EnemyShot(e,n*1.570796f+offset*.12f,245,9);
                if(Enemies.Count<18)AddEnemy(e.X+80,e.Y,2,-1);
            }
            else
            {
                float angle=(float)Math.Atan2(e.TelegraphY-e.Y,e.TelegraphX-e.X);e.ChargeVX=(float)Math.Cos(angle)*390;e.ChargeVY=(float)Math.Sin(angle)*390;e.ChargeTime=.8f;e.Charging=true;
                if(e.BossId==2){for(int n=0;n<16;n++)EnemyShot(e,n*.392699f,240,9);if(Enemies.Count<18){AddEnemy(e.X-80,e.Y,2,-1);AddEnemy(e.X+80,e.Y,0,-1);}}
            }
            Cue("boss");
        }
        private void EnemyShot(Enemy e,float angle,float speed,float damage)
        {if(Bullets.Count<220)Bullets.Add(new Bullet{X=e.X,Y=e.Y,VX=(float)Math.Cos(angle)*speed,VY=(float)Math.Sin(angle)*speed,Life=6,Damage=damage,Hostile=true});}
        private void UpdateBullets(float dt)
        {
            for(int i=Bullets.Count-1;i>=0;i--)
            {
                Bullet b=Bullets[i];b.X+=b.VX*dt;b.Y+=b.VY*dt;b.Life-=dt;bool remove=b.Life<=0||!CanOccupy(b.X,b.Y,1);
                if(!remove&&b.Hostile&&Distance(b.X,b.Y,X,Y)<13){DamagePlayer(b.Damage);remove=true;}
                if(!remove&&!b.Hostile)
                    for(int j=Enemies.Count-1;j>=0;j--)
                    {
                        Enemy e=Enemies[j];if(Distance(e.X,e.Y,b.X,b.Y)>e.Radius+4)continue;
                        float incoming=b.Damage;
                        if(e.Kind==1&&e.GuardBrokenTime<=0&&b.VX*(float)Math.Cos(e.Angle)+b.VY*(float)Math.Sin(e.Angle)<0)incoming*=.2f;
                        ApplyDamage(e,incoming);e.Slow=Math.Max(e.Slow,.45f);Burst(b.X,b.Y,Color.Gold,4,55);remove=true;
                        if(e.HP<=0){Kill(j);if(RhythmMode)return;}break;
                    }
                if(remove&&i<Bullets.Count)Bullets.RemoveAt(i);
            }
        }
        private void ApplyDamage(Enemy e,float damage)
        {
            if(e.Invulnerable)return;
            // A huge hit cannot bypass an entire boss phase; each new attack set gets a turn.
            float floor=e.Kind==3&&e.BossPhase<3?e.MaxHP*(e.BossPhase==1?.665f:.335f):0;
            e.HP=Math.Max(floor,e.HP-damage);
        }
        private void Kill(int index)
        {
            Enemy e=Enemies[index];Enemies.RemoveAt(index);Kills++;Combo++;comboClock=3.5f;int mult=1+Math.Min(4,Combo/5);Score+=(e.Kind==3?1200:e.Kind==1?90:50)*mult;Fans+=e.Kind==3?80:2;
            Burst(e.X,e.Y,e.Kind==3?Color.Violet:Color.Gold,e.Kind==3?48:13,160);Cue("pickup");
            foreach(Quest q in Quests)if(q.Active&&!q.Done&&q.Type=="kill"&&(String.IsNullOrEmpty(q.TargetId)||q.TargetId==e.Id))SetProgress(q,q.Current+1);
            if(Kills%6==0&&DynamicItemCount()<120&&Items.Count<170)Items.Add(new WorldItem{Id="drop"+Kills,Kind=Kills%12==0?"repair":"heal",Name="Suprimento recuperado",X=e.X,Y=e.Y,Act=Act,Active=true});
            if(e.Kind!=3)return;BossDefeated=true;Cue("quest");History.Add("Chefe vencido: "+e.Name);
            foreach(Quest q in Quests)if(q.Active&&q.Type=="boss")SetProgress(q,q.Current+1);
            Say(e.Name+" recuou. O caminho está livre!");
            foreach(Quest q in Quests)if(q.Active&&q.Type=="rhythm"&&!q.Optional){BeginRhythm(q.Id);break;}
        }
        private void DamagePlayer(float damage)
        {
            if(Invulnerable>0||State!=GameState.Playing)return;if(Save.Difficulty==0)damage*=.65f;
            HP-=damage;DamageTaken+=damage;Invulnerable=.65f;Shake=2.5f;Cue("hit");Burst(X,Y,Color.OrangeRed,9,70);
        }
        private void UpdateEscorts(float dt)
        {
            foreach(Npc n in Npcs)
            {
                if(!n.Active||!n.Following||n.Done)continue;Quest q=FindQuest(n.QuestId);if(q==null||!q.Active)continue;
                if(Distance(X,Y,n.X,n.Y)<240)
                {
                    float dx=n.GoalX-n.X,dy=n.GoalY-n.Y,len=Length(dx,dy),step=57*dt;
                    if(len<25){n.Done=true;n.Following=false;SetProgress(q,q.Target);Score+=150;Say(n.Name+" chegou em segurança!");continue;}
                    float mx=dx/len*step,my=dy/len*step;
                    if(CanOccupy(n.X+mx,n.Y,10))n.X+=mx;else if(CanOccupy(n.X,n.Y+(dy>=0?step:-step),10))n.Y+=dy>=0?step:-step;
                    if(CanOccupy(n.X,n.Y+my,10))n.Y+=my;else if(CanOccupy(n.X+(dx>=0?step:-step),n.Y,10))n.X+=dx>=0?step:-step;
                }
                if(n.HP<=0)Defeat(n.Name+" ficou sem energia. Na próxima tentativa, acompanhe de perto e use os reparos.");
                EscortProgress=q.Current;
            }
        }
        private void UpdateHazards()
        {
            foreach(Obstacle o in Obstacles)
            {
                string kind=(o.Kind??"").ToLowerInvariant();if(kind!="hazard"&&kind!="cable"&&kind!="short"&&kind!="track")continue;
                float phase=(HazardClock+(o.X+o.Y)*.003f)%5;
                if(phase>3.8f&&X>o.X-8&&X<o.X+o.W+8&&Y>o.Y-8&&Y<o.Y+o.H+8)DamagePlayer(9);
            }
        }
        private void BeginRhythm(string questId)
        {
            if(RhythmMode)return;if(Carrying){Say("Apoie o equipamento com [G] antes de tocar o refrão.");return;}RepairTargetId="";RepairProgress=0;rhythmQuest=questId;RhythmMode=true;RhythmTime=-2;RhythmBeat=-1;RhythmHits=RhythmMisses=0;BeatPhase=0;rhythmTapped=beatCue=false;
            Bullets.Clear();Enemies.RemoveAll(delegate(Enemy e){return e.Kind!=3;});Say("Prepare o refrão: aperte [F] ou ESPAÇO quando a marca passar pelo centro. Acerte pelo menos 8 de 12 batidas.");Cue("quest");
        }
        private void UpdateRhythm(float dt)
        {
            RhythmTime+=dt;if(RhythmTime<0)return;int beat=(int)Math.Floor(RhythmTime/.6f);BeatPhase=(RhythmTime%.6f)/.6f;
            if(beat!=RhythmBeat)
            {
                if(RhythmBeat>=0&&!rhythmTapped)RhythmMisses++;RhythmBeat=beat;rhythmTapped=beatCue=false;
                if(beat>=12)
                {
                    Quest q=FindQuest(rhythmQuest);
                    if(RhythmHits>=Math.Min(8,q==null?8:q.Target)){if(q!=null)SetProgress(q,q.Target);RhythmMode=false;Say("Boa! A cidade respondeu ao refrão!");return;}
                    RhythmTime=-2;RhythmBeat=-1;RhythmHits=RhythmMisses=0;BeatPhase=0;Say("Mais um ensaio! Toque quando a marca passar no centro.");return;
                }
            }
            if(BeatPhase>=.5f&&!beatCue){beatCue=true;Cue("rhythm");}
        }
        public void RhythmTap()
        {
            if(State!=GameState.Playing||!RhythmMode||RhythmTime<0||RhythmBeat>=12||rhythmTapped)return;rhythmTapped=true;
            if(BeatPhase>=.28f&&BeatPhase<=.72f){RhythmHits++;Score+=65;Fans+=4;Burst(X,Y,Color.Gold,14,130);Cue("quest");}else{RhythmMisses++;Cue("hit");}
        }
        private void FocusOnObjective()
        {
            FocusX=ExitX;FocusY=ExitY;
            Npc destination=DeliveryTarget;if(destination!=null){FocusX=destination.X;FocusY=destination.Y;return;}
            foreach(Quest q in Quests)
            {
                if(!q.Active||q.Optional||q.Done)continue;
                foreach(WorldItem i in Items)if(i.Active&&!i.Collected&&i.QuestId==q.Id)
                {
                    if(q.Type=="circuit"){int number,dot=i.Id.LastIndexOf('.');if(dot<0||!Int32.TryParse(i.Id.Substring(dot+1),out number)||number!=q.Current+1)continue;}
                    if(q.Type=="sequence"||q.Type=="switch"){int[] order={0,2,1};if(q.Current>=order.Length||i.Kind!="switch"+order[q.Current])continue;}
                    FocusX=i.X;FocusY=i.Y;return;
                }
                foreach(Npc n in Npcs)if(n.Active&&!n.Done&&n.QuestId==q.Id){FocusX=n.X;FocusY=n.Y;return;}
                foreach(Enemy e in Enemies)if(q.Type=="boss"&&e.Kind==3){FocusX=e.X;FocusY=e.Y;return;}
            }
        }
        private string CurrentObjective()
        {
            foreach(Quest q in Quests)if(q.Active&&!q.Optional&&!q.Done)return q.Name+" "+q.Current+"/"+q.Target;
            string[] reasons=Stages[Stage].WaitReasons;
            if(reasons!=null&&Act>0&&Act<=reasons.Length&&!String.IsNullOrEmpty(reasons[Act-1]))return reasons[Act-1];
            return "A equipe está concluindo os preparativos desta etapa.";
        }
        private void UpdateStatus()
        {
            if(ReadyToExit()){Status="CAPÍTULO CONCLUÍDO! Vá até a saída e use [F]";FocusX=ExitX;FocusY=ExitY;return;}
            float gate=Stages[Stage].MinSeconds/3f*Act;Status="ATO "+Act+"/3 | "+CurrentObjective()+" | etapa: "+(int)Math.Max(0,gate-Time)+"s";
            if(DefensePaused)Status="Proteção em pausa: "+DefensePauseReason;
            if(Carrying)Status="Levando "+CarriedItem.Name+". [G] apoia o volume para você tocar.";
            if(RhythmMode)Status="REFRÃO "+RhythmHits+"/8 | batida "+Math.Min(12,RhythmBeat+1)+"/12";
            FocusOnObjective();
        }
        private void UpdatePrompt()
        {
            string prompt="",promptKey="";
            if(RhythmMode){prompt="[F] / ESPAÇO — toque no centro";promptKey="rhythm";}
            else if(ReadyToExit()&&Distance(X,Y,ExitX,ExitY)<InteractionRadius){prompt="[F] Seguir para o próximo capítulo";promptKey="exit";}
            else
            {
                WorldItem item;Npc npc;FindInteraction(out item,out npc);
                if(item!=null)
                {
                    promptKey="item:"+item.Id;Quest q=FindQuest(item.QuestId);
                    if(q!=null&&(q.Type=="sequence"||q.Type=="switch"))
                    {string[] next={"SOL","RAIO","LUA"};prompt="[F] "+item.Name+" — próximo: "+next[Math.Min(2,q.Current)];}
                    else if(q!=null&&q.Type=="circuit")prompt="Passe pelo ponto "+(q.Current+1)+" de "+q.Target+" da rota.";
                    else prompt="[F] "+(item.Kind=="purple-door"?"Porta roxa":item.Kind=="cargo"?"Levar "+item.Name:item.Name);
                }
                else if(npc!=null)
                {
                    promptKey="npc:"+(String.IsNullOrEmpty(npc.Id)?npc.Name:npc.Id);
                    if(npc.Role=="delivery"&&Carrying&&npc.QuestId==CarriedQuestId)prompt="[F] Entregar "+CarriedItem.Name+" para "+npc.Name;
                    else if(Carrying&&(npc.Role=="repair"||npc.Role=="rhythm"))prompt="[G] Apoie o equipamento para continuar";
                    else if(npc.Role=="repair"&&!npc.Done)
                    {float amount=repairAmounts.ContainsKey(npc.Id)?repairAmounts[npc.Id]:0;prompt="Segure [F] ou [E] para reparar: "+(int)(amount/RepairDuration*100)+"%";}
                    else prompt="[F] "+npc.Name;
                }
                else if(Carrying){prompt="[F] Apoiar "+CarriedItem.Name+" no chão";promptKey="drop:"+CarriedItem.Id;}
            }
            InteractionPrompt=prompt;
            if(promptKey!=""&&promptKey!=lastPrompt&&promptCooldown<=0){PromptTime=2;PromptShake=.6f;promptCooldown=1.8f;Cue("prompt");}
            lastPrompt=promptKey;
        }
        private void CompleteStage()
        {
            if(State!=GameState.Playing||!ReadyToExit())return;Stars=1+(OptionalDone?1:0)+(secretThisRun?1:0);Score+=300+(int)Math.Max(0,HP)*2;Fans+=60;
            Save.Completed[Stage]=true;Save.Secrets[Stage]|=secretThisRun;Save.BestScores[Stage]=Math.Max(Save.BestScores[Stage],Score);Save.BestStars[Stage]=Math.Max(Save.BestStars[Stage],Stars);Save.Stars[Stage]=Save.BestStars[Stage];
            if(Stage<7)Save.Unlocked=Math.Max(Save.Unlocked,Stage+2);Save.BestScore=Math.Max(Save.BestScore,Score);Save.TotalFans+=Fans;
            Award("Primeiro acorde");if(Stars==3)Award("Tres estrelas");if(Combo>=10)Award("Roda punk");if(Stage==7){Save.TotalWins++;Award("Festival de 2001");}if(Stage==8)Award("Depois da meia-noite");
            ResultText="CAPÍTULO CONCLUÍDO — "+Stars+"/3 estrelas | "+Score+" pontos | +"+Fans+" fãs. "+Stages[Stage].Reward;
            State=Stage==7||Stage==8?GameState.Victory:GameState.Results;Cue(State==GameState.Victory?"victory":"stage");SaveProgress();StartCutscene(4);
        }
        private int DynamicItemCount(){int total=0;foreach(WorldItem item in Items)if(item.Id.StartsWith("drop")||item.Id.StartsWith("supply"))total++;return total;}
        private void SaveProgress(){if(Persist!=null)Persist(Save);}
        private void Award(string name){if(Save.Achievements.Contains(name)||name=="Tres estrelas"&&Save.Achievements.Contains("Três estrelas"))return;Save.Achievements.Add(name);History.Add("Conquista: "+(name=="Tres estrelas"?"Três estrelas":name));}
        private void Defeat(string reason){if(State!=GameState.Playing)return;HP=Math.Max(0,HP);State=GameState.Defeat;ResultText=reason;Cue("death");}
        public void Retry(){StartStage(Stage);}
        public void NextStage(){if(Stage<7)StartStage(Stage+1);else State=GameState.Select;}
        public void TogglePause(){if(State==GameState.Playing)State=GameState.Pause;else if(State==GameState.Pause)State=GameState.Playing;}
        public void ToggleJournal(){if(State==GameState.Journal)State=JournalReturn;else if(State==GameState.Playing||State==GameState.Pause){JournalReturn=State;State=GameState.Journal;}}
        public void ToggleBestiary(){if(State==GameState.Bestiary)State=BestiaryReturn;else{BestiaryReturn=State;State=GameState.Bestiary;}}
        public void Menu(){State=GameState.Title;Dialogue="";}
        private void Burst(float x,float y,Color c,int count,float speed)
        {
            for(int i=0;i<count;i++){float a=Random(0,6.283185f),s=Random(speed*.25f,speed),life=Random(.2f,.6f);Particles.Add(new Particle{X=x,Y=y,VX=(float)Math.Cos(a)*s,VY=(float)Math.Sin(a)*s,Life=life,MaxLife=life,Color=c,Size=Random(1,4)});}
            if(Particles.Count>450)Particles.RemoveRange(0,Particles.Count-450);
        }
        private void UpdateParticles(float dt){for(int i=Particles.Count-1;i>=0;i--){Particle p=Particles[i];p.X+=p.VX*dt;p.Y+=p.VY*dt;p.Life-=dt;if(p.Life<=0)Particles.RemoveAt(i);}}
        private float Random(float min,float max){return min+(float)rng.NextDouble()*(max-min);}
        public static float Length(float x,float y){return (float)Math.Sqrt(x*x+y*y);}
        public static float Distance(float x,float y,float x2,float y2){return Length(x2-x,y2-y);}
        private static float Clamp(float v,float min,float max){return Math.Max(min,Math.Min(max,v));}
    }
}

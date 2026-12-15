using System;
using System.Collections.Generic;
using System.Drawing;

namespace SuplaSP
{
    public sealed class StageDefinition
    {
        public string Name="",Subtitle="",Intro="",Goal="",Reward="",Theme="";
        public string[] WaitReasons=new string[3];
        public Color Sky,Ground,Accent;
        public float Width=1440,Height=960,StartX=100,StartY=480,ExitX=1340,ExitY=480,MinSeconds=315,ActDuration=105;
        public int BossId=-1;
        public List<QuestDefinition> Quests=new List<QuestDefinition>();
        public List<ItemDefinition> Items=new List<ItemDefinition>();
        public List<NpcDefinition> Npcs=new List<NpcDefinition>();
        public List<ObstacleDefinition> Obstacles=new List<ObstacleDefinition>();
        public List<SceneDefinition> Scenes=new List<SceneDefinition>();
        public List<ZoneDefinition> Zones=new List<ZoneDefinition>();
    }
    public sealed class QuestDefinition
    {
        public string Id="",Name="",Description="",Reward="",Type="collect",Flag="",TargetId="";
        public int Act=1,Target=1;
        public bool Optional,Secret;
        public float Duration;
    }
    public sealed class ItemDefinition
    {
        public string Id="",Kind="case",Name="",QuestId="";
        public float X,Y;
        public int Act=1;
        public bool Secret;
    }
    public sealed class NpcDefinition
    {
        public string Id="",Name="",Role="interact",Text="",QuestId="";
        public float X,Y,GoalX,GoalY;
        public int Act=1;
    }
    public sealed class ObstacleDefinition
    {
        public string Kind="crate",Name="";
        public float X,Y,W,H;
        public bool Solid=true;
    }
    public sealed class SceneDefinition
    {
        public string Title="",Year="2001",Location="",Text="",Art="",Speaker="",Shot="wide";
        public int Act;
    }
    public sealed class ZoneDefinition
    {
        public string Name="",Kind="";
        public float X,Y,W,H;
    }
    public sealed class EnemyLore
    {
        public int Kind;
        public string Name="",Role="",Motivation="",Look="",Advice="";
        public Color Color;
    }
    public sealed class BossDefinition
    {
        public int Id;
        public string Name="",Role="",Motivation="",Look="",Advice="",Intro="";
        public Color Color;
    }

    // Campaign content, characters and original narrative for the tour.
    public static class Catalog
    {
        public static readonly EnemyLore[] Enemies = {
            new EnemyLore {Kind=0,Name="Roadie da Trava-Som",Role="Carregador da equipe rival",Motivation="Tenta pegar nossos cases e bloquear a passagem para a equipe de Valter ficar com o horario da banda.",Look="Colete vinho, luvas e cracha de papel. Anda rapido e empurra um carrinho de equipamento.",Advice="Quando vier correndo, use [ESPACO] para sair de lado. Toque depois que ele passar.",Color=Color.FromArgb(227,91,108)},
            new EnemyLore {Kind=1,Name="Seguranca da lista",Role="Bloqueia a passagem para Valter",Motivation="Recebeu uma lista alterada e impede a equipe de passar. Insiste no erro mesmo depois de ver os comprovantes.",Look="Jaqueta preta, bracadeira amarela e prancheta grande. Levanta a prancheta para proteger a frente.",Advice="Nao ataque so pela frente. Desvie da investida e toque pelo lado. [R] abre a guarda por alguns segundos.",Color=Color.FromArgb(226,188,78)},
            new EnemyLore {Kind=2,Name="Tecnico de chiado",Role="Atrasa o teste dos equipamentos",Motivation="Liga retornos fora de fase para a banda perder tempo procurando defeitos que ele mesmo criou.",Look="Macacao azul, fones grandes e um cabo no ombro. Para antes de testar o retorno.",Advice="A marca no chao mostra onde vem o golpe. Saia dela e use os moveis para cortar a linha de ataque.",Color=Color.FromArgb(76,191,204)}
        };
        public static readonly BossDefinition[] Bosses = {
            new BossDefinition {Id=0,Name="Rei do Chiado",Role="Sergio / tecnico da Trava-Som",Motivation="Reteve os componentes que a banda ja pagou e exige outra cobranca para libera-los. Valter prometeu um contrato maior para ele.",Look="Avental azul, protetor de ouvido e barba quadrada. Controla uma bancada cheia de retornos.",Advice="Saia das marcas, espere ele baixar a guarda e ataque. Nas etapas seguintes, as paredes de chiado e os ajudantes fecham os corredores.",Intro="Pode trazer a nota. Sem passar pelo meu teste, essas pecas nao saem!",Color=Color.FromArgb(72,205,205)},
            new BossDefinition {Id=1,Name="Dono da Lista",Role="Cesar / contratado da Trava-Som",Motivation="Guardou as credenciais e trocou uma folha da lista para atrasar Nina. Valter prometeu levar a equipe dele ao palco no lugar da banda.",Look="Blazer roxo, oculos escuros e uma prancheta enorme. Fecha a frente e corre em linha reta.",Advice="Desvie para o lado com [ESPACO]. Quando ele terminar a investida, aproxime-se pela lateral e ataque antes que levante a prancheta.",Intro="Essa folha aqui diz que voces nao entram. Quer discutir com a lista?",Color=Color.FromArgb(190,104,218)},
            new BossDefinition {Id=2,Name="Maestro do Silencio",Role="Valter / produtor da equipe rival",Motivation="Quer tomar o horario da banda no Concreto e Distorcao. Contratou a Trava-Som para atrasar a carga, mexer nas listas e esconder o mapa dos canais.",Look="Casaco branco, gravata vermelha e megafone. Usa a mesa de luz para marcar os ataques do palco.",Advice="Leia as marcas e guarde o dash para cruzar as ondas. Use [R] quando os ajudantes fecharem o caminho. O confronto muda tres vezes.",Intro="Voces demoraram. O horario agora vai para a minha equipe!",Color=Color.FromArgb(240,129,101)}
        };
        public static readonly StageDefinition[] Stages=BuildStages();
        private static StageDefinition[] BuildStages()
        {
            StageDefinition[] stages=new StageDefinition[] {Masp(),Galeria(),Metro(),Oficina(),Augusta(),Garagem(),Vale(),Festival(),Madame()};
            foreach(StageDefinition stage in stages)DecorateMidGround(stage);
            return stages;
        }
        // Two furniture bands frame the broad central route; props are real colliders.
        // Candidate rejection keeps every item, conversation and escort lane clear.
        private static void DecorateMidGround(StageDefinition s)
        {
            string[] kinds;
            if(s.Theme=="masp")kinds=new string[]{"canteiro","banco","banca","banco"};
            else if(s.Theme=="galeria")kinds=new string[]{"banca","banco","rack","banca"};
            else if(s.Theme=="metro")kinds=new string[]{"pillar","turnstile","banco","pillar"};
            else if(s.Theme=="workshop")kinds=new string[]{"rack","crate","banca","crate"};
            else if(s.Theme=="augusta")kinds=new string[]{"speaker","sofa","mixer","sofa"};
            else if(s.Theme=="garage")kinds=new string[]{"amp","sofa","rack","crate"};
            else if(s.Theme=="vale")kinds=new string[]{"crate","canteiro","banco","crate"};
            else if(s.Theme=="festival")kinds=new string[]{"monitor","tower","monitor","crate"};
            else kinds=new string[]{"sofa","pillar","bar","banco"};
            float[] columns={190,430,700,940,1200,80,320,560,820,1080,1310};
            float upper=s.Theme=="metro"?330:350,lower=s.Theme=="metro"?650:600;
            int count=0;
            for(int pass=0;pass<3&&count<8;pass++)
            for(int c=0;c<columns.Length&&count<8;c++)
            for(int band=0;band<2&&count<8;band++)
            {
                string kind=kinds[count%kinds.Length];float w=64,h=36;
                if(kind=="canteiro"){w=76;h=42;}else if(kind=="banco"){w=72;h=24;}
                else if(kind=="banca"){w=70;h=42;}else if(kind=="rack"){w=58;h=46;}
                else if(kind=="speaker"){w=32;h=48;}else if(kind=="sofa"){w=78;h=38;}
                else if(kind=="mixer"){w=66;h=36;}else if(kind=="pillar"){w=36;h=48;}
                else if(kind=="turnstile"){w=74;h=24;}else if(kind=="monitor"){w=52;h=34;}
                else if(kind=="tower"){w=36;h=55;}else if(kind=="bar"){w=76;h=38;}
                else if(kind=="crate"){w=52;h=38;}else if(kind=="amp"){w=48;h=40;}
                float x=columns[c],y=(band==0?upper:lower)+(pass==1?55:pass==2?-55:0);
                if(!SceneryClear(s,x,y,w,h))continue;
                Block(s,x,y,w,h,kind,"Entorno / "+s.Theme+" / "+(count+1));count++;
            }
        }
        private static bool NearProp(float px,float py,float x,float y,float w,float h,float clearance)
        {return px>x-clearance&&px<x+w+clearance&&py>y-clearance&&py<y+h+clearance;}
        private static bool SceneryClear(StageDefinition s,float x,float y,float w,float h)
        {
            if(x<35||y<35||x+w>s.Width-35||y+h>s.Height-35)return false;
            // A common load-in corridor stays visibly open on all nine maps.
            if(y<535&&y+h>425)return false;
            if(NearProp(s.StartX,s.StartY,x,y,w,h,60)||NearProp(s.ExitX,s.ExitY,x,y,w,h,60))return false;
            if(s.BossId>=0&&NearProp(s.Width*.73f,s.Height*.52f,x,y,w,h,95))return false;
            foreach(ObstacleDefinition old in s.Obstacles)
                if(x+w+18>old.X&&x-18<old.X+old.W&&y+h+18>old.Y&&y-18<old.Y+old.H)return false;
            foreach(ItemDefinition item in s.Items)if(NearProp(item.X,item.Y,x,y,w,h,42))return false;
            foreach(NpcDefinition npc in s.Npcs)
            {
                if(NearProp(npc.X,npc.Y,x,y,w,h,55)||NearProp(npc.GoalX,npc.GoalY,x,y,w,h,55))return false;
                if(npc.Role=="escort")
                {
                    float left=Math.Min(npc.X,npc.GoalX)-45,right=Math.Max(npc.X,npc.GoalX)+45;
                    float top=Math.Min(npc.Y,npc.GoalY)-45,bottom=Math.Max(npc.Y,npc.GoalY)+45;
                    if(x+w>left&&x<right&&y+h>top&&y<bottom)return false;
                }
            }
            return true;
        }
        private static StageDefinition Stage(string name,string subtitle,string theme,Color ground,Color accent,string intro,string goal)
        {
            StageDefinition s=new StageDefinition {Name=name,Subtitle=subtitle,Theme=theme,Intro=intro,Goal=goal,Reward="Proxima parada liberada no mapa.",Ground=ground,Sky=Color.FromArgb(20,25,40),Accent=accent};
            Zone(s,"Entrada",theme,24,24,432,912);Zone(s,"Area central",theme,456,24,528,912);Zone(s,"Saida",theme,984,24,432,912);return s;
        }
        private static void Zone(StageDefinition s,string name,string kind,float x,float y,float w,float h)
        {s.Zones.Add(new ZoneDefinition {Name=name,Kind=kind,X=x,Y=y,W=w,H=h});}
        private static void Scene(StageDefinition s,int act,string title,string speaker,string shot,string text,string place)
        {s.Scenes.Add(new SceneDefinition {Act=act,Title=title,Year="2001",Location=place,Speaker=speaker,Shot=shot,Text=text,Art=s.Theme});}
        private static void Q(StageDefinition s,string id,int act,string name,string description,string type,int target,bool optional,string flag,float duration)
        {s.Quests.Add(new QuestDefinition {Id=id,Act=act,Name=name,Description=description,Type=type,Target=target,Optional=optional,Secret=flag.Length>0,Flag=flag,Duration=duration,Reward=optional?"+220 pontos e +20 fas":"+150 pontos e +12 fas"});}
        private static void Item(StageDefinition s,string id,int act,string kind,string name,string quest,float x,float y,bool secret)
        {s.Items.Add(new ItemDefinition {Id=id,Act=act,Kind=kind,Name=name,QuestId=quest,X=x,Y=y,Secret=secret});}
        private static void Person(StageDefinition s,string id,int act,string name,string text,string quest,float x,float y)
        {s.Npcs.Add(new NpcDefinition {Id=id,Act=act,Role="normal",Name=name,Text=text,QuestId=quest,X=x,Y=y,GoalX=x,GoalY=y});}
        private static void Hold(StageDefinition s,string id,int act,string name,string point,float x,float y)
        {
            Q(s,id,act,name,"Fique perto do alvo marcado e afaste os rivais por 90s. A contagem para se voce sair ou um rival chegar perto.","defend",90,false,"",90);
            s.Quests[s.Quests.Count-1].TargetId=id+".point";
            s.Npcs.Add(new NpcDefinition {Id=id+".point",Act=act,Role="defend",Name=point,Text="Fique por perto e afaste quem chegar. A barra precisa completar 90 segundos.",QuestId=id,X=x,Y=y,GoalX=x,GoalY=y});
        }
        private static void Escort(StageDefinition s,string id,int act,string name,string actor,string text,float x,float y,float gx,float gy)
        {
            Q(s,id,act,name,"Aperte [F] para chamar "+actor+" e acompanhe ate o destino. Se voce se afastar, a pessoa espera.","escort",1,false,"",0);
            s.Npcs.Add(new NpcDefinition {Id=id+".npc",Act=act,Role="escort",Name=actor,Text=text,QuestId=id,X=x,Y=y,GoalX=gx,GoalY=gy});
        }
        private static void Delivery(StageDefinition s,string id,int act,string name,int target,string actor,float x,float y,bool optional,string flag)
        {
            Q(s,id,act,name,"Pegue uma caixa com [F] e leve para "+actor+". [F] entrega; [G] apoia no chao para lutar. Leve uma por vez ("+target+" no total).","delivery",target,optional,flag,0);
            s.Npcs.Add(new NpcDefinition {Id=id+".receiver",Act=act,Role="delivery",Name=actor,Text="Traga uma caixa de cada vez. Chegou perto de mim? Aperte [F] para entregar.",QuestId=id,X=x,Y=y,GoalX=x,GoalY=y});
        }
        private static void Repair(StageDefinition s,string id,int act,string name,string[] points,float[,] positions)
        {
            Q(s,id,act,name,"Aproxime-se de cada alvo e segure [F] ou [E] por 2,5s para consertar. Sao "+points.Length+" reparos; solte para pausar.","repair",points.Length,false,"",0);
            for(int i=0;i<points.Length;i++)s.Npcs.Add(new NpcDefinition {Id=id+".fix."+(i+1),Act=act,Role="repair",Name=points[i],Text="Segure [F] ou [E] por 2,5 segundos para terminar o conserto.",QuestId=id,X=positions[i,0],Y=positions[i,1],GoalX=positions[i,0],GoalY=positions[i,1]});
        }
        private static void Circuit(StageDefinition s,string id,int act,string name,string[] points,float[,] positions,bool optional)
        {
            Q(s,id,act,name,"Passe pelos "+points.Length+" marcadores na ordem numerada. Basta se aproximar: nao precisa apertar [F]. O proximo numero aparece no mapa.","circuit",points.Length,optional,"",0);
            for(int i=0;i<points.Length;i++)Item(s,id+"."+(i+1),act,"checkpoint",(i+1)+" / "+points[i],id,positions[i,0],positions[i,1],false);
        }
        private static void Sequence(StageDefinition s,string id,int act,string name,float[,] positions)
        {
            Q(s,id,act,name,"Aperte [F] nos paineis nesta ordem: SOL, RAIO, LUA. Se errar, comece novamente pelo SOL.","sequence",3,false,"",0);
            Item(s,id+".sol",act,"switch0","SOL",id,positions[0,0],positions[0,1],false);
            Item(s,id+".raio",act,"switch2","RAIO",id,positions[1,0],positions[1,1],false);
            Item(s,id+".lua",act,"switch1","LUA",id,positions[2,0],positions[2,1],false);
        }
        private static void Rhythm(StageDefinition s,string id,int act,string name,string actor,float x,float y,bool optional)
        {
            Q(s,id,act,name,"Fale com "+actor+" usando [F]. Depois, aperte [F] ou ESPACO no centro da barra: acerte 8 das 12 batidas.","rhythm",8,optional,"",0);
            s.Npcs.Add(new NpcDefinition {Id=id+".player",Act=act,Role="rhythm",Name=actor,Text="Vou marcar doze batidas. Acerte oito. Se errar, a gente tenta de novo.",QuestId=id,X=x,Y=y,GoalX=x,GoalY=y});
        }
        private static void Block(StageDefinition s,float x,float y,float w,float h,string kind,string name)
        {s.Obstacles.Add(new ObstacleDefinition {X=x,Y=y,W=w,H=h,Kind=kind,Name=name});}
        private static void Hazard(StageDefinition s,float x,float y,float w,float h,string kind,string name)
        {s.Obstacles.Add(new ObstacleDefinition {X=x,Y=y,W=w,H=h,Kind=kind,Name=name,Solid=false});}
        private static void Basics(StageDefinition s,int stage)
        {
            Item(s,"water.a",1,"heal","Agua de coco","",90,180,false);Item(s,"water.b",2,"heal","Garrafa de agua","",1310,790,false);Item(s,"water.c",3,"heal","Agua da equipe","",720,870,false);
            Item(s,"repair.1a",1,"repair","Kit de reparo","",360,540,false);Item(s,"repair.1b",1,"repair","Fita e conectores","",520,620,false);
            Item(s,"repair.2a",2,"repair","Kit da equipe","",840,540,false);Item(s,"repair.2b",2,"repair","Conectores extras","",920,380,false);
            Item(s,"repair.3a",3,"repair","Kit do palco","",1180,600,false);Item(s,"repair.3b",3,"repair","Cabos de reserva","",1240,400,false);
            Q(s,"local.zine",1,"Fanzine escondido","Encontre o fanzine desta fase e aperte [F] para pegar.","collect",1,true,"",0);s.Quests[s.Quests.Count-1].Secret=true;
            Item(s,"local.zine.item",1,"zine","Fanzine #"+(stage+1),"local.zine",1320,110,true);
        }
        private static StageDefinition Masp()
        {
            StageDefinition s=Stage("01 / VAO LIVRE DO MASP","A van quebrou. O show nao pode esperar.","masp",Color.FromArgb(172,165,133),Color.FromArgb(235,203,81),"A van quebrou perto do MASP e os cases ficaram espalhados. Leve tudo a Dito enquanto a equipe organiza a saida para o Concreto e Distorcao.","Leve os cases a Dito, arrume o carrinho e acompanhe a carga ate a van.");
            s.Zones[0].Name="Praca e bancas";s.Zones[0].Kind="plaza";s.Zones[1].Name="Sob o vao livre";s.Zones[1].Kind="museum";s.Zones[2].Name="Jardim e ponto da van";s.Zones[2].Kind="garden";
            Block(s,240,250,200,80,"canteiro","Jardim baixo");Block(s,240,650,200,80,"canteiro","Canteiro da praca");
            Block(s,800,260,150,90,"canteiro","Arvores do passeio");Block(s,1040,650,180,70,"canteiro","Jardim da van");
            Block(s,600,130,120,90,"banca","Jornais e cartazes");Block(s,620,720,160,40,"banco","Banco do encontro");
            Delivery(s,"masp.cases",1,"Levar os quatro cases",4,"Dito da van",170,450,false,"");
            Item(s,"case.mic",1,"cargo","Case do microfone","masp.cases",220,170,false);Item(s,"case.guitar",1,"cargo","Case da guitarra","masp.cases",1040,180,false);Item(s,"case.pedal",1,"cargo","Case da pedaleira","masp.cases",1180,780,false);Item(s,"case.cables",1,"cargo","Case dos cabos","masp.cases",600,650,false);
            Hold(s,"masp.encontro",1,"Cuidar dos cases entregues","a mesa dos cases",380,480);
            Q(s,"masp.vinyl",1,"Os discos do Ze","Ache os tres discos marcados na praca e aperte [F] para pegar. Ze guarda um convite para quem ajudar.","collect",3,true,"masp.vinyl",0);
            Person(s,"ze",1,"Ze do vinil","A van me deu um susto e os discos cairam. Sao tres. Me ajuda? Depois te mostro um lugar bom para tocar.","",160,820);
            Item(s,"vinyl.a",1,"vinyl","Disco vermelho","masp.vinyl",150,780,true);Item(s,"vinyl.b",1,"vinyl","Disco azul","masp.vinyl",860,150,true);Item(s,"vinyl.c",1,"vinyl","Disco amarelo","masp.vinyl",1300,840,true);
            Q(s,"masp.equipe",2,"Combinar a proxima parada","Fale com Lia, Rafa e Luis usando [F]. Cada um precisa confirmar sua parte antes da saida.","interact",3,false,"",0);
            Person(s,"panfleteira",2,"Lia dos cartazes","Os panfletos estao na Galeria do Rock. Eu seguro a distribuicao enquanto voces buscam.","masp.equipe",640,380);
            Person(s,"fotografo",2,"Rafa da foto","Ja avisei o pessoal do centro. Vou acompanhar voces e registrar o show.","masp.equipe",840,630);
            Person(s,"motorista",2,"Luis do transporte","Dito consertou a mangueira e a van ja anda. Falta destravar a roda do carrinho e apertar a trava dos cases.","masp.equipe",1180,420);
            Repair(s,"masp.divulgacao",2,"Arrumar o carrinho da carga",new string[]{"Roda do carrinho","Trava dos cases"},new float[,]{{720,350},{900,600}});
            Rhythm(s,"masp.refrain",2,"Tocar com Nando", "Nando da lata",480,800,true);
            Escort(s,"masp.van",3,"Acompanhar Beto ate a van","Beto dos cases","Vou empurrar esse carrinho ate a van. Fica por perto para nao deixarem a carga para tras.",1040,480,1310,480);
            Delivery(s,"masp.partida",3,"Entregar o que falta na van",2,"Cris da carga",1220,520,false,"");
            Item(s,"masp.last.a",3,"cargo","Caixa de ferramentas","masp.partida",850,350,false);Item(s,"masp.last.b",3,"cargo","Caixa de suportes","masp.partida",1020,780,false);
            Basics(s,0);Story(s,0);return s;
        }
        private static StageDefinition Galeria()
        {
            StageDefinition s=Stage("02 / GALERIA DO ROCK","Os cartazes estao prontos. Falta levar.","galeria",Color.FromArgb(127,120,111),Color.FromArgb(238,184,89),"A banda passa na Galeria para buscar cartazes, camisetas e credenciais. Enquanto as lojas terminam os pedidos, a Trava-Som tenta atrapalhar as entregas.","Entregue os impressos, fale com os lojistas e confira a rota de saida.");
            s.Zones[0].Name="Lojas de vinil";s.Zones[0].Kind="recordshop";s.Zones[1].Name="Corredor das galerias";s.Zones[1].Kind="arcade";s.Zones[2].Name="Oficinas e terraco";s.Zones[2].Kind="rooftop";
            Block(s,220,160,170,90,"banca","Loja de discos");Block(s,220,700,170,90,"banca","Estamparia");Block(s,560,150,230,90,"banca","Balcao de fanzines");Block(s,560,700,230,90,"rack","Arquivo de capas");Block(s,960,160,200,90,"banca","Loja de instrumentos");Block(s,960,700,200,90,"banca","Oficina de camisetas");Block(s,470,350,48,190,"pillar","Pilar do corredor");Block(s,870,430,48,190,"pillar","Pilar da galeria");
            Delivery(s,"galeria.papeis",1,"Levar os pedidos a Mara",3,"Mara da embalagem",580,480,false,"");
            Item(s,"paper.a",1,"cargo","Caixa de panfletos","galeria.papeis",140,300,false);Item(s,"paper.b",1,"cargo","Caixa de camisetas","galeria.papeis",730,300,false);Item(s,"paper.c",1,"cargo","Caixa de credenciais","galeria.papeis",1240,280,false);
            Hold(s,"galeria.impressao",1,"Proteger a impressao","a mesa da impressora",420,480);
            Q(s,"galeria.zine",1,"As quatro edicoes do fanzine","Procure quatro fanzines e pegue com [F]. O editor agradece com um convite para uma noite no Madame.","collect",4,true,"galeria.zine",0);
            Item(s,"zine.a",1,"zine","Edicao de bandas","galeria.zine",140,840,true);Item(s,"zine.b",1,"zine","Edicao de fotografia","galeria.zine",380,350,true);Item(s,"zine.c",1,"zine","Edicao de cartazes","galeria.zine",830,110,true);Item(s,"zine.d",1,"zine","Edicao de poesia","galeria.zine",1260,820,true);
            Q(s,"galeria.contatos",2,"Confirmar as encomendas","Fale com Vera e Tonho usando [F] para confirmar o endereco do deposito e da oficina.","interact",2,false,"",0);
            Person(s,"lojista.a",2,"Vera dos discos","O amplificador esta no deposito da Republica. Nina precisa falar com a manutencao antes de retirar.","galeria.contatos",650,390);
            Person(s,"lojista.b",2,"Tonho das estampas","A oficina ficou de trocar os conectores. Levem a nota: o sujeito do balcao vive cobrando de novo.","galeria.contatos",1120,610);
            Q(s,"galeria.corredor",2,"Abrir caminho para as lojas","Afaste seis integrantes da Trava-Som. Use clique esquerdo para tocar e [R] para romper a guarda.","kill",6,false,"",0);
            Circuit(s,"galeria.rota",3,"Conferir o caminho da carga",new string[]{"Loja de camisetas","Corredor dos fundos","Porta de carga"},new float[,]{{1090,370},{1240,600},{1300,760}},false);
            Escort(s,"galeria.entrega",3,"Acompanhar Joana ate a saida","Joana da entrega","Os panfletos estao nesse carrinho. Vamos pela porta de carga, sem cortar as lojas.",980,480,1320,480);
            Repair(s,"galeria.carga",3,"Arrumar os carrinhos",new string[]{"Roda do carrinho vermelho","Trava do carrinho azul"},new float[,]{{1080,560},{1260,360}});
            Basics(s,1);Story(s,1);return s;
        }
        private static StageDefinition Metro()
        {
            StageDefinition s=Stage("03 / ESTACAO REPUBLICA","O amplificador da apresentacao precisa seguir viagem.","metro",Color.FromArgb(139,169,156),Color.FromArgb(76,185,181),"O amplificador usado numa apresentacao cultural ficou no deposito da estacao. Nina vai busca-lo junto com o painel e os cabos da equipe.","Conserte o equipamento de audio, acompanhe Nina e entregue o amplificador ao carregador.");
            s.Zones.Clear();Zone(s,"Saguao de acesso","concourse",24,24,1392,288);Zone(s,"Passarela de manutencao","service",24,312,1392,336);Zone(s,"Plataforma e deposito","platform",24,648,1392,288);
            Block(s,200,360,160,120,"rack","Armario de ferramentas");Block(s,1050,380,160,120,"rack","Quadro de manutencao");Block(s,500,150,70,180,"pillar","Pilar do saguao");Block(s,800,650,70,180,"pillar","Pilar da plataforma");Block(s,260,170,130,30,"turnstile","Catracas");Block(s,1100,700,140,30,"turnstile","Portao do deposito");
            Hazard(s,480,450,510,34,"track","Passarela em manutencao");
            Sequence(s,"metro.energia",1,"Ligar o painel de audio",new float[,]{{160,250},{1260,260},{720,180}});
            Repair(s,"metro.teste",1,"Consertar os cabos da apresentacao",new string[]{"Conector do painel de audio","Cabo da fonte"},new float[,]{{580,550},{720,350}});
            Circuit(s,"metro.memoria",1,"Aprender o caminho do deposito",new string[]{"Mapa no saguao","Plataforma","Portao do deposito"},new float[,]{{120,100},{720,850},{1320,180}},true);
            Escort(s,"metro.nina",2,"Acompanhar Nina ao deposito","Nina","Se eu parar, e porque voce ficou longe. Vem pelo corredor de baixo: a passarela do meio esta em manutencao.",150,570,1130,570);
            Q(s,"metro.retirada",2,"Pegar a autorizacao","Fale com Mara e Gil usando [F]. Os dois precisam conferir o nome da banda para liberar a carga.","interact",2,false,"",0);
            Person(s,"metro.handoff.a",2,"Mara da manutencao","Nina esta na lista. Vou assinar a retirada do amplificador.","metro.retirada",1180,630);
            Person(s,"metro.handoff.b",2,"Gil do deposito","A fonte vai junto. Diga ao carregador para conferir os dois volumes.","metro.retirada",1250,210);
            Delivery(s,"metro.amp",3,"Entregar amplificador e fonte",2,"Otavio da carga",1220,620,false,"");
            Item(s,"metro.amp.item",3,"cargo","Case do amplificador","metro.amp",320,780,false);Item(s,"metro.fonte",3,"cargo","Caixa da fonte","metro.amp",950,760,false);
            Q(s,"metro.confirmacao",3,"Conferir a retirada","Fale com Sonia [F] depois de buscar os volumes para confirmar o destino da carga.","interact",1,false,"",0);
            Person(s,"metro.porter",3,"Sonia do deposito","O carregador leva tudo ate a rua. Voces seguem para Santa Ifigenia para buscar os conectores.","metro.confirmacao",1300,540);
            Hold(s,"metro.embarque",3,"Proteger a area de retirada","a carga da manutencao",1180,800);
            Basics(s,2);Story(s,2);return s;
        }
        private static StageDefinition Oficina()
        {
            StageDefinition s=Stage("04 / SANTA IFIGENIA","Peca paga nao se cobra duas vezes.","workshop",Color.FromArgb(100,116,113),Color.FromArgb(76,205,211),"A banda pagou pelo conserto dos cabos, mas o tecnico contratado pela Trava-Som reteve as pecas. Nina vai provar o pagamento e recuperar o material.","Leve as pecas ao balcao, teste os canais e recupere a nota com o Rei do Chiado.");s.BossId=0;
            s.Zones[0].Name="Balcao das pecas";s.Zones[0].Kind="market";s.Zones[1].Name="Oficina de reparos";s.Zones[1].Kind="workshop";s.Zones[2].Name="Bancada do Chiado";s.Zones[2].Kind="store";
            Block(s,200,180,210,90,"banca","Pecas e conectores");Block(s,200,690,210,90,"rack","Instrumentos aguardando reparo");Block(s,600,140,220,100,"rack","Estoque de componentes");Block(s,600,720,220,100,"banca","Bancada de solda");Block(s,1040,250,160,80,"monitor","Retornos de teste");Block(s,1040,640,160,80,"monitor","Caixas de teste");
            Hazard(s,700,450,140,35,"short","Cabo desencapado");
            Delivery(s,"oficina.pecas",1,"Levar as pecas a Nina",3,"Nina da bancada",460,560,false,"");
            Item(s,"oficina.fuse",1,"cargo","Caixa de fusiveis","oficina.pecas",160,120,false);Item(s,"oficina.plug",1,"cargo","Caixa de conectores","oficina.pecas",850,280,false);Item(s,"oficina.cord",1,"cargo","Caixa de cabos","oficina.pecas",900,800,false);
            Repair(s,"oficina.bancada",1,"Arrumar a bancada de teste",new string[]{"Tomada de teste","Cabo do multimetro"},new float[,]{{460,480},{540,340}});
            Q(s,"oficina.rapida",1,"Ajudar os outros musicos","Pegue os tres pedidos com [F] antes de acabar o prazo de 95s do ato.","timed",3,true,"",95);
            Item(s,"repair.a",1,"case","Pedal reparado","oficina.rapida",180,460,false);Item(s,"repair.b",1,"case","Cabo do violao","oficina.rapida",700,600,false);Item(s,"repair.c",1,"case","Fonte pequena","oficina.rapida",1240,800,false);
            Sequence(s,"oficina.teste",2,"Testar os tres canais",new float[,]{{480,240},{900,660},{780,420}});
            Hold(s,"oficina.patch",2,"Proteger a mesa de teste","a mesa da Nina",820,550);
            Q(s,"oficina.boss",3,"Vencer o Rei do Chiado","Desvie das marcas no chao e ataque quando ele baixar a guarda. O confronto tem tres etapas.","boss",1,false,"",0);
            Q(s,"oficina.nota",3,"Pegar a nota de retirada","Pegue a nota no balcao de carga com [F]. Ela comprova que o equipamento foi liberado.","collect",1,false,"",0);
            Item(s,"oficina.invoice",3,"map","Nota de retirada","oficina.nota",1270,770,false);
            Basics(s,3);Story(s,3);return s;
        }
        private static StageDefinition Augusta()
        {
            StageDefinition s=Stage("05 / HANGAR 110 - BOM RETIRO","Uma lista trocada na porta.","augusta",Color.FromArgb(59,55,51),Color.FromArgb(242,98,73),"A equipe vai ao Hangar 110 para conferir o equipamento emprestado. Cesar, contratado da Trava-Som, alterou a lista e tenta impedir Nina de entrar.","Conserte a mesa, acompanhe Nina aos bastidores e recupere as credenciais com Cesar.");s.BossId=1;
            s.Zones[0].Name="Saguao e bilheteria";s.Zones[0].Kind="foyer";s.Zones[1].Name="Pista do Hangar";s.Zones[1].Kind="dancefloor";s.Zones[2].Name="Bastidores do Hangar";s.Zones[2].Kind="backstage";
            Block(s,200,140,170,85,"bar","Balcao do clube");Block(s,220,700,180,70,"sofa","Sofa da entrada");Block(s,510,200,50,95,"speaker","Caixa da pista");Block(s,850,680,50,95,"speaker","Caixa lateral");Block(s,1010,160,190,65,"mixer","Mesa de som");Block(s,1100,700,120,70,"rack","Estoque dos bastidores");
            Hazard(s,600,300,18,320,"cable","Cabo da pista");Hazard(s,950,270,18,340,"cable","Cabo dos bastidores");
            Sequence(s,"augusta.patch",1,"Conferir a ordem dos canais",new float[,]{{180,300},{1260,250},{740,220}});
            Repair(s,"augusta.passagem",1,"Consertar a mesa de som",new string[]{"Conector da mesa","Retorno do palco"},new float[,]{{440,480},{780,650}});
            Escort(s,"augusta.nina",2,"Acompanhar Nina aos bastidores","Nina","Eu levo os papeis e voce fica de olho nos cases. Aqueles cabos marcados estao em curto; vamos com calma.",170,480,1190,480);
            Hold(s,"augusta.credenciais",2,"Proteger a conferencia","a mesa das credenciais",1120,570);
            Q(s,"augusta.invite",2,"Pegar o convite com Lia","Converse com Lia na entrada usando [F]. Ela explica como abrir a porta roxa e chegar ao Madame Sata.","interact",1,true,"augusta.invite",0);
            Person(s,"lia.roxa",2,"Lia do correio","Ze falou dos discos, e o editor falou dos fanzines. Se voce ajudou os dois, este convite completa a lista da porta roxa.","augusta.invite",320,820);
            Item(s,"augusta.purple",1,"purple-door","Porta roxa","",1380,180,true);
            Q(s,"augusta.boss",3,"Recuperar a lista com Cesar","Cesar protege a frente com a prancheta. Desvie da investida e ataque pelo lado quando ele parar.","boss",1,false,"",0);
            Delivery(s,"augusta.pulseiras",3,"Entregar as credenciais da equipe",2,"Paula da conferência",1240,520,false,"");
            Item(s,"wrist.a",3,"cargo","Caixa de credenciais da tecnica","augusta.pulseiras",1260,360,false);Item(s,"wrist.b",3,"cargo","Caixa de credenciais da banda","augusta.pulseiras",1260,840,false);
            Basics(s,4);Story(s,4);return s;
        }
        private static StageDefinition Garagem()
        {
            StageDefinition s=Stage("06 / BIXIGA - GARAGEM 013","Um ultimo ensaio antes do Concreto e Distorcao.","garage",Color.FromArgb(127,85,59),Color.FromArgb(239,168,90),"Com o equipamento liberado, a banda se encontra na garagem de um amigo. Bia quer ouvir o baixo; Duda quer acertar a entrada. Ainda da tempo de ensaiar.","Converse com a banda, conserte os equipamentos e termine o ensaio no ritmo certo.");
            s.Zones[0].Name="Patio da garagem";s.Zones[0].Kind="courtyard";s.Zones[1].Name="Sala do ensaio";s.Zones[1].Kind="rehearsal";s.Zones[2].Name="Oficina e carga";s.Zones[2].Kind="garage";
            Block(s,230,220,160,70,"sofa","Sofa dos amigos");Block(s,230,690,140,70,"rack","Pecas antigas");Block(s,650,180,160,80,"amp","Amplificador do ensaio");Block(s,640,690,180,80,"mixer","Mesa da banda");Block(s,1050,220,180,70,"rack","Instrumentos");Block(s,1070,690,130,80,"crate","Cases de transporte");
            Hazard(s,520,450,220,18,"cable","Extensao do ensaio");
            Q(s,"garage.banda",1,"Combinar o ensaio","Fale com Bia e Duda usando [F]. As duas precisam confirmar o teste antes da banda sair.","interact",2,false,"",0);
            Person(s,"bia",1,"Bia do baixo","No Hangar o retorno estava baixo. Primeiro a gente se escuta, depois aumenta o volume.","garage.banda",400,350);
            Person(s,"duda",1,"Duda da bateria","Minha entrada vem depois de quatro tempos. No ensaio ninguem precisa adivinhar.","garage.banda",1040,620);
            Repair(s,"garage.montagem",1,"Consertar o equipamento do ensaio",new string[]{"Cabo do amplificador","Fonte da pedaleira"},new float[,]{{720,370},{970,390}});
            Circuit(s,"garage.kit",2,"Conferir o kit de estrada",new string[]{"Palhetas","Baquetas extras","Fita e etiquetas","Bateria de pedal"},new float[,]{{130,820},{420,120},{930,820},{1270,340}},false);
            Sequence(s,"garage.retorno",2,"Testar os retornos na ordem",new float[,]{{850,280},{1100,460},{780,760}});
            Delivery(s,"garage.memoria",2,"Guardar as caixas de fotos e fitas",2,"Malu do arquivo",250,820,true,"");
            Item(s,"garage.photo",2,"cargo","Caixa de fotos do primeiro ensaio","garage.memoria",460,840,true);Item(s,"garage.tape.old",2,"cargo","Caixa de fitas demo","garage.memoria",1280,840,true);
            Q(s,"garage.saida",3,"Conferir a saida da garagem","Fale com Nina, Dito e Lia usando [F]. Confirme os cabos, o transporte e as credenciais.","interact",3,false,"",0);
            Person(s,"garage.nina",3,"Nina","Cabos testados e conectores firmes. Se faltar alguma coisa no palco, nao foi por falta de aviso.","garage.saida",1010,380);
            Person(s,"garage.dito",3,"Dito","Ja fiz a conta: entra tudo na van e ainda sobra banco para quem vai tocar.","garage.saida",1300,550);
            Person(s,"garage.lia",3,"Lia","As credenciais estao comigo. Agora vamos chegar antes do publico.","garage.saida",1150,840);
            Rhythm(s,"garage.bis",3,"Acertar o final da musica","Nando",500,820,false);
            Basics(s,5);Story(s,5);return s;
        }
        private static StageDefinition Vale()
        {
            StageDefinition s=Stage("07 / VALE DO ANHANGABAU","Chegou a hora de montar o festival.","vale",Color.FromArgb(100,129,112),Color.FromArgb(214,205,107),"A estrutura do Concreto e Distorcao esta pronta para receber as bandas. Leve a carga ao ponto certo e ajude a abrir o caminho da montagem.","Entregue os cases, acompanhe Dito e libere os equipamentos da entrada.");
            s.Zones[0].Name="Jardins do vale";s.Zones[0].Kind="garden";s.Zones[1].Name="Patio de montagem";s.Zones[1].Kind="loading";s.Zones[2].Name="Acesso ao palco";s.Zones[2].Kind="stageyard";
            Block(s,230,180,200,80,"canteiro","Jardim do vale");Block(s,230,710,180,70,"canteiro","Bancos e sombra");Block(s,620,160,160,85,"crate","Carga do festival");Block(s,650,720,170,75,"crate","Caixas identificadas");Block(s,1030,250,160,60,"tower","Torre de montagem");Block(s,1030,650,160,60,"monitor","Retornos em espera");
            Delivery(s,"vale.carga",1,"Entregar os cases na montagem",4,"Beto da montagem",510,480,false,"");
            Item(s,"vale.case.a",1,"cargo","Cases da bateria","vale.carga",160,300,false);Item(s,"vale.case.b",1,"cargo","Cases das guitarras","vale.carga",530,620,false);Item(s,"vale.case.c",1,"cargo","Case do baixo","vale.carga",920,180,false);Item(s,"vale.case.d",1,"cargo","Caixa da tecnica","vale.carga",1240,780,false);
            Hold(s,"vale.recebimento",1,"Proteger a carga na entrada","a carga recebida",420,480);
            Escort(s,"vale.equipe",2,"Acompanhar Dito pela montagem","Dito","O carrinho vai pelo meio. Se voce cortar caminho, eu paro aqui para nao perder a equipe.",160,480,1200,480);
            Repair(s,"vale.rampa",2,"Destravar os cases da rampa",new string[]{"Roda do case grande","Trava do case pequeno"},new float[,]{{580,350},{1200,620}});
            Q(s,"vale.ajuda",2,"Buscar o que a outra banda perdeu","Pegue os tres objetos com [F] antes do prazo de 100s deste ato. Eles pertencem a banda que toca depois.","timed",3,true,"",100);
            Item(s,"vale.help.a",2,"case","Cabo da outra banda","vale.ajuda",380,850,false);Item(s,"vale.help.b",2,"case","Suporte de microfone","vale.ajuda",830,320,false);Item(s,"vale.help.c",2,"case","Caixa de palhetas","vale.ajuda",1320,840,false);
            Q(s,"vale.check",3,"Confirmar luz, som e acesso","Fale com Rafa, Nina e Lia usando [F]. Cada um confirma uma parte da entrada da banda.","interact",3,false,"",0);
            Person(s,"vale.luz",3,"Rafa da luz","Os cabos de luz passam pela lateral. No palco, olhe as marcas antes de atravessar.","vale.check",980,370);
            Person(s,"vale.som",3,"Nina","Sumiu o mapa dos canais de som. Vi o Valter com a folha perto da mesa. Ele contratou a Trava-Som.","vale.check",1260,440);
            Person(s,"vale.stage",3,"Lia do palco","Eu resolvo o acesso. Voces recuperam os papeis e entram juntos, combinado?","vale.check",1280,810);
            Repair(s,"vale.pronto",3,"Arrumar o acesso ao palco",new string[]{"Conector da entrada","Cabo do retorno lateral"},new float[,]{{1180,500},{950,720}});
            Basics(s,6);Story(s,6);return s;
        }
        private static StageDefinition Festival()
        {
            StageDefinition s=Stage("08 / CONCRETO E DISTORCAO","O publico chegou. A banda tambem.","festival",Color.FromArgb(39,35,57),Color.FromArgb(245,183,92),"O publico espera em frente ao palco. Nina precisa testar os canais, mas Valter tomou a mesa e escondeu o mapa dos canais. Ninguem vai embora sem ouvir a banda.","Conserte o som, teste os retornos, enfrente Valter e toque o bis.");s.BossId=2;s.Reward="Concreto e Distorcao concluido. Voce pode repetir os capitulos.";
            s.Zones[0].Name="Bastidores do festival";s.Zones[0].Kind="backstage";s.Zones[1].Name="Palco principal";s.Zones[1].Kind="deck";s.Zones[2].Name="Frente de palco";s.Zones[2].Kind="audience";
            Block(s,230,210,70,110,"rack","Racks dos bastidores");Block(s,230,650,70,110,"rack","Cases da banda");Block(s,580,210,70,75,"monitor","Monitor de voz");Block(s,580,660,70,75,"monitor","Monitor do baixo");Block(s,1120,180,55,110,"tower","Torre da luz");Block(s,1120,690,55,110,"tower","Torre lateral");
            Sequence(s,"festival.power",1,"Ligar os circuitos do palco",new float[,]{{160,180},{1280,780},{760,150}});
            Repair(s,"festival.pa",1,"Consertar o som principal",new string[]{"Conector da caixa principal","Cabo da mesa"},new float[,]{{450,480},{820,340}});
            Circuit(s,"festival.patch",2,"Testar os quatro retornos",new string[]{"Voz","Baixo","Guitarra","Bateria"},new float[,]{{380,300},{430,800},{850,250},{1240,830}},false);
            Hold(s,"festival.monitor",2,"Proteger os retornos","a mesa de retornos",860,480);
            Circuit(s,"festival.publico",2,"Ouvir o som da plateia",new string[]{"Lateral esquerda","Centro da plateia","Lateral direita"},new float[,]{{720,870},{1320,650},{1320,300}},true);
            Q(s,"festival.boss",3,"Tirar Valter da mesa","Desvie dos ataques marcados e venca as tres etapas do Maestro do Silencio. Use [R] para abrir espaco.","boss",1,false,"",0);
            Q(s,"festival.bis",3,"Tocar o bis do Papito","Depois do chefe, aperte [F] ou ESPACO quando a marca passar no centro. Acerte 8 das 12 batidas.","rhythm",8,false,"",0);
            Basics(s,7);Story(s,7);return s;
        }
        private static StageDefinition Madame()
        {
            StageDefinition s=Stage("EXTRA / MADAME SATA","O show acabou, mas a noite continua.","madame",Color.FromArgb(47,31,55),Color.FromArgb(177,109,211),"O convite de Lia leva a banda ao Madame Sata depois do festival. Jo reservou o salao para um show pequeno. Ela so precisa de ajuda para terminar a montagem.","Conserte a mesa, leve os cartazes a Jo e toque com a banda no salao.");s.Reward="Show secreto concluido. Madame Sata continua no mapa.";
            s.Zones[0].Name="Saguao do casarao";s.Zones[0].Kind="foyer";s.Zones[1].Name="Salao do Madame";s.Zones[1].Kind="salon";s.Zones[2].Name="Porao e palco secreto";s.Zones[2].Kind="cellar";
            Block(s,220,200,150,90,"sofa","Sofa da entrada");Block(s,220,690,160,80,"banca","Arquivo de cartazes");Block(s,590,150,80,180,"pillar","Coluna do salao");Block(s,800,650,80,180,"pillar","Coluna do casarao");Block(s,1040,180,180,70,"bar","Balcao do salao");Block(s,1080,700,80,90,"speaker","Caixa do palco secreto");
            Circuit(s,"madame.portas",1,"Encontrar o caminho do salao",new string[]{"Foyer","Escada","Porta do salao"},new float[,]{{150,130},{740,380},{1270,820}},false);
            Repair(s,"madame.acolhida",1,"Consertar a mesa do salao",new string[]{"Tomada da mesa","Cabo do microfone"},new float[,]{{440,480},{660,560}});
            Delivery(s,"madame.arquivo",2,"Levar os cartazes para Jo",4,"Jo da montagem",980,570,false,"");
            Item(s,"madame.z.a",2,"cargo","Cartaz do show de domingo","madame.arquivo",140,820,false);Item(s,"madame.z.b",2,"cargo","Cartaz da noite de bandas","madame.arquivo",480,180,false);Item(s,"madame.z.c",2,"cargo","Cartaz do porao","madame.arquivo",940,850,false);Item(s,"madame.z.d",2,"cargo","Cartaz do show secreto","madame.arquivo",1300,300,false);
            Sequence(s,"madame.restauro",2,"Ligar a luz do salao",new float[,]{{900,350},{1180,640},{700,800}});
            Q(s,"madame.amigos",2,"Conversar antes do show","Fale com Lia e Rui usando [F]. Eles ficaram esperando a banda depois do festival.","interact",2,true,"",0);
            Person(s,"madame.foto",2,"Lia da foto","A foto do festival ficou boa. Depois do show eu tiro outra com todo mundo junto.","madame.amigos",480,800);
            Person(s,"madame.poeta",2,"Rui do caderno","Eu vim pelo baixo e fiquei pela bateria. Pode tocar alto, mas deixa a conversa para depois da musica.","madame.amigos",1260,620);
            Q(s,"madame.palco",3,"Confirmar o show pequeno","Fale com Jo, Nina e Bia usando [F]. Confirme a luz, o som e a entrada da banda.","interact",3,false,"",0);
            Person(s,"madame.luz",3,"Jo da luz","Luz pronta. Nao vai ter fila de entrada nem disputa de horario: e so entrar e tocar.","madame.palco",1000,360);
            Person(s,"madame.som",3,"Nina","Microfone testado. Dessa vez os cabos ficaram onde a gente deixou.","madame.palco",1240,480);
            Person(s,"madame.banda",3,"Bia","A gente carregou case o dia inteiro. Agora eu quero tocar mais uma.","madame.palco",1180,830);
            Rhythm(s,"madame.bis",3,"Tocar no salao do Madame","Duda",740,860,false);
            Basics(s,8);Story(s,8);return s;
        }
        private static void Story(StageDefinition s,int chapter)
        {
            if(chapter==0)
            {
                s.WaitReasons=new string[]{"Dito ainda esta prendendo os cases na van.","Lia ainda esta conferindo os contatos da equipe.","Cris ainda esta fechando a carga da van."};
                Scene(s,0,"SAO PAULO, 2001","Narrador","wide","Fim da tarde. O Concreto e Distorcao abre hoje no centro. A banda cruza a Paulista quando a van de Dito para de vez.","Avenida Paulista");
                Scene(s,0,"O MOTOR PAROU","Dito","travel","Os cases estao inteiros, mas alguns cairam na calcada. Traga um por vez. Se apertar, apoie no chao com [G] e abra caminho.","MASP / van");
                Scene(s,0,"VAMOS BUSCAR","Supla","detail","Nina, confere os cabos. Eu junto os cases. A gente nao vai cancelar o show por causa dessa van!","MASP / cases na praca");
                Scene(s,2,"PROXIMA PARADA","Lia","duo","Os panfletos estao na Galeria do Rock. Fala com o Rafa e com o Luis antes de sair: cada um precisa saber para onde vai.","MASP / mesa de cartazes");
                Scene(s,2,"ANTES DE LEVAR","Luis","detail","A van voltou a funcionar. Arruma a roda do carrinho e a trava dos cases para ninguem derrubar a carga no caminho.","MASP / carrinho de carga");
                Scene(s,3,"EU LEVO O CARRINHO","Beto","medium","Os cases grandes vao comigo. Fica perto ate a van. Nao quero deixar uma guitarra sozinha no meio da praca.","MASP / ponto de carga");
                Scene(s,3,"SO FALTAM DUAS CAIXAS","Cris","close","Ferramentas e suportes ficaram para tras. Me entrega as duas caixas e eu termino de fechar a carga.","MASP / lateral da van");
                Scene(s,4,"CARGA FECHADA","Dito","travel","Pronto. Eu levo os instrumentos. Voces passam na Galeria e pegam o material que a Lia encomendou.","Paulista / saida da van");
                Scene(s,4,"A GENTE SE ENCONTRA LA","Supla","band","Case salvo, banda inteira. Agora vamos buscar esses cartazes antes que o pessoal ache que nao vai ter show!","Paulista / caminho para o centro");
            }
            else if(chapter==1)
            {
                s.WaitReasons=new string[]{"A impressao das credenciais ainda esta terminando.","Tonho ainda esta conferindo as notas das encomendas.","Mara ainda esta prendendo as caixas no carrinho."};
                Scene(s,0,"A GALERIA AINDA ESTA ABERTA","Narrador","wide","Na Galeria do Rock, os pedidos da banda estao divididos entre tres lojas. Mara espera no corredor para embalar tudo junto.","Centro / Galeria do Rock");
                Scene(s,0,"UMA CAIXA DE CADA VEZ","Mara","medium","Panfletos, camisetas e credenciais. Me traz as tres caixas com cuidado. Nao adianta chegar com a guitarra e esquecer o nome na porta.","Galeria / mesa de embalagem");
                Scene(s,0,"QUEM ESTA ATRAPALHANDO?","Lia","duo","Aqueles sujeitos vieram com a Trava-Som. Estao passando na frente dos pedidos para atrasar a nossa entrega.","Galeria / corredor de lojas");
                Scene(s,2,"A NOTA ESTA COMIGO","Tonho","detail","Guardei a nota dos conectores. Na oficina, confiram o que foi pago antes de aceitar outra cobranca.","Galeria / estamparia");
                Scene(s,2,"ABRE O CORREDOR","Supla","medium","As lojas precisam trabalhar. Vamos tirar essa turma do caminho, sem quebrar a mercadoria dos outros.","Galeria / corredor central");
                Scene(s,3,"CONFERIR A SAIDA","Joana","travel","O carrinho passa pela porta dos fundos. Marca o caminho, conserta as duas rodas e vem comigo ate a carga.","Galeria / carrinhos de entrega");
                Scene(s,3,"UM ASSUNTO A MAIS","Vera","close","O amplificador esta no deposito da Republica. Nina conhece a pessoa que vai liberar a retirada.","Galeria / balcao de discos");
                Scene(s,4,"OS PEDIDOS ESTAO CERTOS","Mara","detail","Tres caixas, tudo embalado. As credenciais ficam com a Lia. O resto pode seguir na van.","Galeria / porta de carga");
                Scene(s,4,"AGORA E COM A NINA","Supla","travel","Valeu, pessoal! Vamos buscar esse amplificador e terminar o que falta. Hoje a cidade vai ouvir a banda inteira.","Centro / caminho para a Republica");
            }
            else if(chapter==2)
            {
                s.WaitReasons=new string[]{"Nina ainda esta testando o painel de audio.","Gil ainda esta conferindo a autorizacao da retirada.","O carregador ainda esta prendendo o amplificador no carrinho."};
                Scene(s,0,"O AMPLIFICADOR ESTA NO DEPOSITO","Nina","wide","O amplificador foi usado numa apresentacao cultural aqui na estacao. A equipe guardou tudo no deposito. Vou conferir os papeis para levar os dois volumes.","Estacao Republica / saguao");
                Scene(s,0,"OS CABOS DA APRESENTACAO","Mara","detail","O painel foi guardado com o amplificador. Sao os cabos da apresentacao da equipe. Confiram os conectores antes de ligar os canais.","Republica / equipamento de audio");
                Scene(s,0,"PELO CORREDOR DE BAIXO","Nina","travel","A faixa do meio esta em manutencao. Vamos pelo corredor inferior. Se voce ficar longe, eu espero.","Republica / acesso ao deposito");
                Scene(s,2,"NOME CONFERIDO","Mara","close","Nina, sua autorizacao esta certa. Gil ainda precisa conferir a retirada. Encontra com ele no outro lado do saguao.","Republica / posto da manutencao");
                Scene(s,2,"NAO ESQUECA A FONTE","Gil","detail","O amplificador e uma caixa; a fonte e outra. Sem a fonte, nem o melhor guitarrista faz esse equipamento ligar.","Republica / guiche do deposito");
                Scene(s,3,"DOIS VOLUMES PARA OTAVIO","Sonia","medium","Otavio recebe tudo no ponto de carga. Levem uma caixa por vez. Depois eu confiro a saida no papel.","Republica / plataforma de servico");
                Scene(s,3,"CUIDADO NA RETIRADA","Otavio","duo","Deixa os volumes comigo e mantem a area livre. Ninguem quer um amplificador tombando no caminho.","Republica / carga do deposito");
                Scene(s,4,"A RETIRADA FOI REGISTRADA","Sonia","detail","Equipamento e fonte liberados. A van espera na rua. A proxima parada e a oficina dos conectores.","Republica / saida de servico");
                Scene(s,4,"AGORA TEM AMPLIFICADOR","Supla","band","Microfone, guitarra e amplificador. Ja temos quase tudo. Falta buscar o conserto que a gente pagou.","Centro / trajeto para Santa Ifigenia");
            }
            else if(chapter==3)
            {
                s.WaitReasons=new string[]{"Nina ainda esta conferindo os componentes recebidos.","A mesa ainda esta terminando o teste de ruido.","Nina ainda esta conferindo a nota para liberar a carga."};
                Scene(s,0,"CONSERTO PAGO","Nina","wide","A nota da Galeria mostra que os conectores ja foram pagos. Sergio, o tecnico da Trava-Som, quer cobrar tudo outra vez.","Santa Ifigenia / oficina");
                Scene(s,0,"A CAIXA ESTA ALI","Supla","detail","Os componentes estao na bancada. Eu levo as caixas. Voce confere e separa o que e da banda.","Oficina / estoque de pecas");
                Scene(s,0,"O REI DO CHIADO","Sergio","boss","Sem passar pelo meu teste, nada sai. Pode trazer o papel que quiser: hoje quem manda nos retornos sou eu.","Oficina / bancada do tecnico");
                Scene(s,2,"TESTE DE VERDADE","Nina","duo","A bancada voltou a funcionar. Agora liga os tres canais na ordem. Eu preciso ouvir o teste sem essa turma cercando a mesa.","Oficina / mesa da Nina");
                Scene(s,2,"NAO CHEGA MAIS PERTO","Sergio","close","Querem levar as pecas e me deixar sem contrato? Entao vamos ver quem aguenta ficar na frente dessas caixas.","Oficina / retornos de teste");
                Scene(s,3,"OLHA A MARCA NO CHAO","Nina","detail","Ele carrega o retorno antes de disparar. Sai da marca, espera a abertura e toca. Nao tenta atravessar o golpe.","Oficina / corredor dos amplificadores");
                Scene(s,3,"A NOTA VAI JUNTO","Supla","boss","A gente veio buscar o que pagou. Depois dessa, a nota vai ficar bem em cima do case para ninguem esquecer.","Oficina / bancada principal");
                Scene(s,4,"EQUIPAMENTO LIBERADO","Nina","detail","As pecas estao certas e a nota esta assinada. Sergio nao tem mais o que reter. Vamos conferir o material no Hangar.","Santa Ifigenia / balcao de carga");
                Scene(s,4,"SEM MAIS COBRANCA","Supla","travel","Guarda essa nota, Nina. Se aparecer outro Rei do Chiado, voce mostra o papel e eu mostro a guitarra.","Santa Ifigenia / saida da oficina");
            }
            else if(chapter==4)
            {
                s.WaitReasons=new string[]{"O tecnico ainda esta conferindo os canais da mesa.","Paula ainda esta corrigindo os nomes na lista.","A equipe ainda esta recolhendo o equipamento emprestado."};
                Scene(s,0,"BOM RETIRO, ANTES DO SHOW","Narrador","wide","A banda chega ao Hangar 110 para conferir o equipamento emprestado. Na entrada, a lista nao bate com os comprovantes de Nina.","Bom Retiro / Hangar 110");
                Scene(s,0,"ESSE PAPEL FOI TROCADO","Nina","detail","Tenho a confirmacao e os nomes da equipe. Cesar veio com a Trava-Som e colocou outra folha em cima da lista certa.","Hangar 110 / conferencia de acesso");
                Scene(s,0,"PRIMEIRO, A MESA","Supla","medium","Vamos deixar o som pronto e resolver os nomes. Quem esta esperando para trabalhar nao tem culpa dessa confusao.","Hangar 110 / mesa de som");
                Scene(s,2,"VEM COMIGO","Nina","travel","Levo os comprovantes aos bastidores. Fica perto e cuidado com os cabos sinalizados. A equipe precisa entrar junta.","Hangar 110 / corredor central");
                Scene(s,2,"UM CONVITE DEPOIS DO SHOW","Lia","close","Ze comentou dos discos e o editor dos fanzines. Se voce ajudou os dois, meu convite completa o acesso da porta roxa.","Hangar 110 / entrada");
                Scene(s,3,"CESAR NAO LARGA A LISTA","Paula","duo","Os nomes ja foram conferidos. Falta Cesar devolver a folha e as caixas de credenciais. Ele esta nos bastidores.","Hangar 110 / mesa das credenciais");
                Scene(s,3,"OLHA O TAMANHO DA PRANCHETA","Supla","boss","Ele fecha a frente inteira. Vou sair da investida e entrar pelo lado. Ninguem vai ficar para fora por causa desse papel.","Hangar 110 / bastidores");
                Scene(s,4,"A EQUIPE TODA ENTROU","Paula","detail","Credenciais conferidas. A lista original voltou para a mesa. O equipamento da banda esta liberado.","Hangar 110 / acesso de carga");
                Scene(s,4,"ULTIMO ENSAIO","Nina","band","Vamos para a garagem no Bixiga. Depois de tanto carregar e consertar, ainda precisamos tocar juntos antes do festival.","Bom Retiro / van da banda");
            }
            else if(chapter==5)
            {
                s.WaitReasons=new string[]{"Bia e Duda ainda estao afinando os instrumentos.","Nina ainda esta testando os retornos.","Dito ainda esta prendendo os cases da viagem."};
                Scene(s,0,"UMA GARAGEM EMPRESTADA","Narrador","wide","No Bixiga, a garagem de um amigo vira sala de ensaio. Tem sofa, cabo pelo chao e pouco tempo para acertar a ultima musica.","Bixiga / Garagem 013");
                Scene(s,0,"QUERO OUVIR O BAIXO","Bia","close","No teste anterior eu ouvi todo mundo, menos eu. Antes de aumentar o volume, vamos acertar esse retorno.","Garagem / amplificador do baixo");
                Scene(s,0,"QUATRO TEMPOS","Duda","band","Eu conto quatro. Ninguem entra no terceiro porque se empolgou. Hoje o final vai sair junto.","Garagem / bateria");
                Scene(s,2,"COISA PEQUENA FAZ FALTA","Nina","detail","Confere palhetas, baquetas, fita e bateria de pedal nessa ordem. Depois liga os retornos. Prefiro descobrir o defeito aqui.","Garagem / kit de estrada");
                Scene(s,2,"FOTOS E FITAS GUARDADAS","Malu","close","Achei uma caixa de fotos do primeiro ensaio. As fitas demo estao em outra. Se der tempo, traz as duas para eu guardar.","Garagem / armario de discos");
                Scene(s,3,"CADA UM CONFERE UMA COISA","Lia","duo","Eu fico com as credenciais. Nina confere os cabos, Dito confere a van e voce fecha a musica com Nando.","Garagem / saida para a rua");
                Scene(s,3,"VAMOS TOCAR ESSE FINAL","Nando","band","Sao doze batidas. Acerta oito e a banda entra junto. Se sair torto, a gente ensaia outra vez.","Garagem / ensaio final");
                Scene(s,4,"AGORA SIM","Duda","band","Todo mundo entrou no mesmo tempo. Nao mexe mais no arranjo dentro da van, Papito.","Garagem / banda reunida");
                Scene(s,4,"PROXIMA PARADA: MONTAGEM","Dito","travel","Case preso e banco livre. Vamos para o vale antes que o resto da equipe comece a procurar a banda.","Bixiga / embarque da van");
            }
            else if(chapter==6)
            {
                s.WaitReasons=new string[]{"Beto ainda esta conferindo as etiquetas dos cases.","A montagem ainda esta liberando o corredor de carga.","Rafa ainda esta terminando o teste de luz."};
                Scene(s,0,"CHEGOU A MONTAGEM","Narrador","wide","O vale recebe os equipamentos do Concreto e Distorcao. As bandas dividem o acesso ao palco, e qualquer case parado atrasa todo mundo.","Vale do Anhangabau");
                Scene(s,0,"CADA CASE NO SEU LUGAR","Beto","detail","Os cases da banda tem etiqueta. Traga os quatro lotes para eu conferir. O que ficar no meio da rampa nao sobe.","Anhangabau / recebimento");
                Scene(s,0,"EU VOU PELO MEIO","Dito","travel","O carrinho passa por esse corredor. Preciso de alguem perto para avisar quando a turma da Trava-Som tentar atravessar.","Anhangabau / corredor de carga");
                Scene(s,2,"DUAS RODAS PRESAS","Nina","detail","Tem dois cases travados na rampa. Aperta as rodas e confere as travas. Nao adianta empurrar com tudo e derrubar a carga.","Anhangabau / rampa da montagem");
                Scene(s,2,"A BANDA SEGUINTE TAMBEM PRECISA","Lia","medium","O pessoal que toca depois perdeu tres objetos na correria. Se der tempo, pega para eles. O show nao termina na nossa musica.","Anhangabau / espera dos musicos");
                Scene(s,3,"UM PAPEL SUMIU","Nina","close","O mapa dos canais desapareceu da pasta. Vi Valter com a folha perto da mesa. Ele e quem chamou a Trava-Som.","Anhangabau / acesso ao palco");
                Scene(s,3,"VOCE CUIDA DO CAMINHO","Rafa","duo","Eu termino o teste de luz. Fala com a equipe, conserta os dois cabos da entrada e leva a banda ate o palco.","Anhangabau / torre lateral");
                Scene(s,4,"ENTRADA LIBERADA","Lia","medium","Acesso pronto, equipe completa e carga conferida. Falta recuperar a folha com Valter. O publico ja esta la.","Anhangabau / porta do palco");
                Scene(s,4,"CHEGA DE CARREGAR","Supla","crowd","A gente atravessou a cidade para tocar. Vamos entrar juntos e resolver o ultimo problema com o som ligado.","Concreto e Distorcao / frente de palco");
            }
            else if(chapter==7)
            {
                s.WaitReasons=new string[]{"Nina ainda esta verificando a energia da mesa.","A equipe ainda esta terminando a passagem de som.","A ultima musica ainda esta terminando. Fique no palco."};
                Scene(s,0,"CONCRETO E DISTORCAO","Narrador","crowd","O publico chegou. A bateria esta montada, os instrumentos estao afinados e a banda espera o sinal de entrada.","Concreto e Distorcao / palco principal");
                Scene(s,0,"CADE A FOLHA?","Nina","detail","Sem o mapa dos canais eu preciso conferir cada canal outra vez. Conserta a mesa e passa pelos retornos na ordem que eu marquei.","Festival / mesa de som");
                Scene(s,0,"O MAESTRO DO SILENCIO","Valter","boss","Esse horario pode render mais com a minha equipe. Voces perderam o papel, perderam o prazo. Agora saiam da frente.","Festival / comando do palco");
                Scene(s,2,"A BANDA JA ESTA PRONTA","Bia","band","O baixo esta chegando. Duda me escuta e eu escuto a guitarra. Nao deixa ninguem mexer nessa mesa agora.","Festival / retornos do palco");
                Scene(s,2,"O PUBLICO VAI OUVIR","Supla","crowd","Da para tocar em garagem, praca ou palco grande. Mas hoje essa turma veio ate aqui. Vamos fazer valer a espera.","Festival / microfone central");
                Scene(s,3,"OLHO NAS MARCAS","Nina","detail","Valter esta misturando os golpes dos outros dois. Le o chao, sai da area marcada e responde quando ele abrir espaco.","Festival / passagem lateral");
                Scene(s,3,"AGORA E COM A BANDA","Supla","boss","Pode largar essa mesa, Valter. A equipe resolveu cada problema que voce deixou. O proximo barulho vai ser o nosso.","Festival / confronto final");
                Scene(s,4,"C'MON KIDS!","Supla","band","Esse bis e para quem carregou caixa, fez cartaz, consertou cabo e veio ouvir. A banda agradece. C'MON KIDS!","Concreto e Distorcao / bis");
                Scene(s,4,"DEPOIS DA ULTIMA MUSICA","Lia","crowd","Se voce ajudou Ze e o editor, passa na porta roxa. O convite que eu te dei leva a um show menor, depois da meia-noite.","Festival / saida dos musicos");
            }
            else
            {
                s.WaitReasons=new string[]{"Jo ainda esta preparando o salao.","A equipe ainda esta pendurando os cartazes.","A banda esta terminando a ultima musica do salao."};
                Scene(s,0,"DEPOIS DA MEIA-NOITE","Narrador","wide","O convite de Lia leva a banda ao Madame Sata. O show do festival acabou, mas no casarao ainda tem gente esperando outra musica.","Bixiga / Madame Sata");
                Scene(s,0,"O SALAO E LOGO ALI","Jo","travel","Segue as placas pela entrada e pela escada. A mesa esta com um mau contato. Se voces ajudarem na montagem, eu abro o salao.","Madame / entrada");
                Scene(s,0,"HOJE CABE MAIS UMA","Supla","duo","A gente tocou para um monte de gente e ainda tem vontade. Vamos arrumar isso e chamar a banda.","Madame / entrada do salao");
                Scene(s,2,"CARTAZ NA PAREDE","Jo","detail","Os quatro cartazes ficaram separados pelo casarao. Traz um por vez para eu pendurar. Depois acende os tres paineis de luz.","Madame / mesa de montagem");
                Scene(s,2,"A FOTO VAI FICAR BOA","Lia","close","Ze estava falando dos discos ate agora. O editor trouxe os fanzines. Os dois vieram ver o show de quem ajudou no caminho.","Madame / salao");
                Scene(s,3,"SEM CORRERIA AGORA","Nina","medium","Mesa testada. Luz pronta. A gente confirma com Jo e Bia e deixa Duda puxar a entrada.","Madame / palco do salao");
                Scene(s,3,"CONTA QUATRO PARA MIM","Bia","band","Eu disse que queria tocar mais uma. Agora ninguem precisa correr para guardar o case. Bora fazer esse final direito.","Madame / banda reunida");
                Scene(s,4,"UMA ULTIMA NOITE","Supla","crowd","Obrigado pelo convite, pelo salao e pela paciencia. Essa vai para quem ficou ate o fim. Papito nao esquece!","Madame / fim do show secreto");
                Scene(s,4,"AMANHA TEM MAIS CASE","Dito","travel","Muito bonito. Agora me ajuda a guardar os instrumentos? A van ainda nao aprendeu a carregar nada sozinha.","Madame / saida da banda");
            }
        }
    }
}

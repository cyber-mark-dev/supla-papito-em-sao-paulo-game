using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SuplaSP
{
    // Original pixel assets and camera renderer. No world-sized bitmap is kept;
    // tile/zone and object drawing is culled to the 640x312 visible rectangle.
    public sealed class GameRenderer : IDisposable
    {
        public int SelectedStage, SettingIndex, JournalScroll;
        public float AimX=320,AimY=180;
        private Graphics g;
        private float time,animateTime,previousTime,cameraX,cameraY,shakeX,shakeY;
        private int lastStage=-1;
        private bool reducedMotion;
        private readonly Dictionary<int,SolidBrush> brushes=new Dictionary<int,SolidBrush>();
        private static readonly Color Ink=Color.FromArgb(12,13,23),Cream=Color.FromArgb(249,239,215),Pink=Color.FromArgb(255,84,135),Cyan=Color.FromArgb(81,230,219),Gold=Color.FromArgb(255,211,82),Muted=Color.FromArgb(141,153,177);
        private static readonly string[] Titles={"VAO LIVRE DO MASP","GALERIA DO ROCK","ESTACAO REPUBLICA","SANTA IFIGENIA","HANGAR 110 / BOM RETIRO","ENSAIO NO BIXIGA","VALE DO ANHANGABAU","CONCRETO E DISTORCAO","MADAME SATA"};
        private static readonly string[] Destinations={"RECUPERE OS CASES E REUNA A EQUIPE","BUSQUE O MATERIAL DE DIVULGACAO","BUSQUE O AMPLIFICADOR NO METRO","CONSERTE O EQUIPAMENTO","LIBERE A ENTRADA DA BANDA","ENSAIE COM A BANDA","LEVE O EQUIPAMENTO AO PALCO","MONTE O PALCO E FACA O SHOW","PREPARE O SHOW SECRETO"};
        public GameRenderer() { }
        public PointF ScreenToWorld(float x,float y) { return new PointF(x+cameraX-shakeX,y-48+cameraY-shakeY); }
        public float CameraX {get{return cameraX;}}
        public float CameraY {get{return cameraY;}}
        private SolidBrush B(Color c)
        {
            int key=c.ToArgb();SolidBrush b;
            if(!brushes.TryGetValue(key,out b))
            {
                // Shapes consume brushes synchronously; safe bounded recycling.
                if(brushes.Count>=768){foreach(SolidBrush old in brushes.Values)old.Dispose();brushes.Clear();}
                b=new SolidBrush(c);brushes.Add(key,b);
            }
            return b;
        }
        private void R(Color c,float x,float y,float w,float h){if(w>0&&h>0)g.FillRectangle(B(c),(int)x,(int)y,(int)w,(int)h);}
        private void Line(Color c,int x1,int y1,int x2,int y2)
        {
            int dx=Math.Abs(x2-x1),sx=x1<x2?1:-1,dy=-Math.Abs(y2-y1),sy=y1<y2?1:-1,err=dx+dy;
            for(;;){R(c,x1,y1,1,1);if(x1==x2&&y1==y2)break;int e=2*err;if(e>=dy){err+=dy;x1+=sx;}if(e<=dx){err+=dx;y1+=sy;}}
        }
        private void Box(int x,int y,int w,int h,Color c){R(c,x,y,w,1);R(c,x,y+h-1,w,1);R(c,x,y,1,h);R(c,x+w-1,y,1,h);}
        private void Panel(int x,int y,int w,int h,Color accent){R(Color.FromArgb(242,19,22,35),x,y,w,h);Box(x,y,w,h,Color.FromArgb(61,69,94));R(accent,x,y,3,h);}
        private void Text(string s,int x,int y,Color c,int scale){T(s,x,y,c,scale);}
        private bool Visible(float x,float y,float w,float h){return x+w>=cameraX-26&&y+h>=cameraY-26&&x<=cameraX+666&&y<=cameraY+338;}
        private static float Clamp(float v,float lo,float hi){return Math.Max(lo,Math.Min(hi,v));}
        private static int Clamp(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
        private static float Distance(float x,float y,float a,float b){float dx=x-a,dy=y-b;return(float)Math.Sqrt(dx*dx+dy*dy);}
        public void Render(Graphics target,GameModel m,float uiTime)
        {
            g=target;time=uiTime;reducedMotion=m.Save.ReducedMotion;animateTime=reducedMotion?0:uiTime;
            g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.Half;g.Clear(Ink);
            if(m.State==GameState.Title){Title(m);return;}
            if(m.State==GameState.Select){Select(m);return;}
            if(m.State==GameState.Settings){Settings(m);return;}
            if(m.State==GameState.Credits){Credits();return;}
            if(m.State==GameState.Cutscene){Cutscene(m);return;}
            if(m.State==GameState.Bestiary){Bestiary(m);return;}
            World(m);
            if(m.State==GameState.Pause)Pause(m);
            else if(m.State==GameState.Journal)Journal(m);
            else if(m.State==GameState.Results)Results(m,false);
            else if(m.State==GameState.Defeat)Results(m,true);
            else if(m.State==GameState.Victory)Victory(m);
        }
        private void Camera(GameModel m)
        {
            float maxX=Math.Max(0,m.WorldWidth-640),maxY=Math.Max(0,m.WorldHeight-312);
            float tx=Clamp(m.X-320,0,maxX),ty=Clamp(m.Y-156,0,maxY);
            float dt=Clamp(time-previousTime,0,.1f);previousTime=time;
            if(lastStage!=m.Stage||reducedMotion||dt<=0){cameraX=tx;cameraY=ty;lastStage=m.Stage;}
            else {float t=1-(float)Math.Exp(-dt*12);cameraX+=(tx-cameraX)*t;cameraY+=(ty-cameraY)*t;}
            cameraX=(float)Math.Round(cameraX);cameraY=(float)Math.Round(cameraY);
            float shake=m.Save.Shake&&!reducedMotion?Math.Min(5,m.Shake):0;
            shakeX=(float)Math.Round(Math.Sin(time*79)*shake);shakeY=(float)Math.Round(Math.Cos(time*67)*shake);
        }
        private void World(GameModel m)
        {
            Camera(m);GraphicsState state=g.Save();g.SetClip(new Rectangle(0,48,640,312));
            g.TranslateTransform(-cameraX+shakeX,48-cameraY+shakeY);
            Floor(m);ZoneDetails(m);SceneDressing(m);Telegraphs(m);
            foreach(Obstacle o in m.Obstacles)if(Visible(o.X,o.Y,o.W,o.H))DrawObstacle(o,m);
            DrawExit(m);
            foreach(WorldItem item in m.Items)if(!item.Collected&&item.Active&&Visible(item.X-18,item.Y-23,36,46))Item(item,m);
            foreach(Npc npc in m.Npcs)if(npc.Active&&Visible(npc.X-22,npc.Y-28,44,50))NpcSprite(npc,m);
            foreach(Bullet b in m.Bullets)if(Visible(b.X-8,b.Y-8,16,16))
            {
                Color c=b.Hostile?Pink:Cyan;R(Color.FromArgb(60,c),b.X-3,b.Y-3,7,7);R(c,b.X-1,b.Y-1,3,3);
                float len=(float)Math.Sqrt(b.VX*b.VX+b.VY*b.VY);if(len>0)Line(c,(int)b.X,(int)b.Y,(int)(b.X-b.VX/len*6),(int)(b.Y-b.VY/len*6));
            }
            foreach(Enemy e in m.Enemies)if(Visible(e.X-36,e.Y-45,72,90))EnemySprite(e,m);
            bool walking=Math.Abs(m.X-playerPrevX)+Math.Abs(m.Y-playerPrevY)>.1f;playerPrevX=m.X;playerPrevY=m.Y;
            if(m.Invulnerable<=0||(int)(time*16)%2==0)Player((int)m.X,(int)m.Y,walking?(int)(animateTime*10)%2:0,m.PulseEffect>0,1,m.Carrying);
            if(m.PulseEffect>0)
            {
                int radius=(int)((1-m.PulseEffect/.45f)*145);
                for(int a=0;a<360;a+=6){double r=a*Math.PI/180;R(Gold,m.X+(float)Math.Cos(r)*radius,m.Y+(float)Math.Sin(r)*radius,2,2);}
            }
            foreach(Particle p in m.Particles)if(Visible(p.X,p.Y,p.Size,p.Size))
            {int alpha=(int)(Clamp(p.Life/Math.Max(.001f,p.MaxLife),0,1)*8)*28;R(Color.FromArgb(Math.Min(224,alpha),p.Color),p.X,p.Y,Math.Max(1,p.Size),Math.Max(1,p.Size));}
            if(m.State==GameState.Playing&&!m.RhythmMode&&!m.Carrying)
            {
                int ax=(int)m.AimX,ay=(int)m.AimY;Box(ax-4,ay-4,9,9,Cream);R(Pink,ax,ay,1,1);R(Cream,ax-7,ay,2,1);R(Cream,ax+6,ay,2,1);
            }
            g.Restore(state);Hud(m);Minimap(m);MissionFeedback(m);Interaction(m);
            if(m.MessageTime>0&&!String.IsNullOrEmpty(m.Message)&&m.State==GameState.Playing&&!m.RhythmMode)
            {
                Panel(90,58,460,37,Gold);Wrap(m.Message,100,66,440,Cream,1,10);
            }
            if(m.RhythmMode&&m.State==GameState.Playing)Rhythm(m);
        }
        private float playerPrevX,playerPrevY;
        private void Floor(GameModel m)
        {
            int stage=Clamp(m.Stage,0,8);StageDefinition def=Catalog.Stages[stage];
            Color baseColor=FloorColor(stage,"");R(baseColor,0,0,m.WorldWidth,m.WorldHeight);
            foreach(ZoneDefinition zone in def.Zones)if(Visible(zone.X,zone.Y,zone.W,zone.H))
                R(FloorColor(stage,zone.Kind),zone.X,zone.Y,zone.W,zone.H);
            int tile=stage==2?16:stage==5||stage==7?24:32;
            int left=Math.Max(0,(int)(cameraX/tile)*tile),top=Math.Max(0,(int)(cameraY/tile)*tile);
            for(int y=top;y<Math.Min(m.WorldHeight,cameraY+340);y+=tile)
            for(int x=left;x<Math.Min(m.WorldWidth,cameraX+666);x+=tile)
            {
                int hash=((x/tile)*17+(y/tile)*31)&7;
                Color seam;
                if(stage==0)
                {
                    seam=Color.FromArgb(140,145,134);R(seam,x,y,tile,1);R(Color.FromArgb(208,204,181),x,y+1,1,tile-1);
                    int wave=(int)(Math.Sin(x*.012)*35);if((y+wave)%160<tile)R(Color.FromArgb(105,115,110),x,y+tile/2,tile,3);
                    if(hash==0)R(Color.FromArgb(152,156,143),x+8,y+13,3,1);
                }
                else if(stage==1)
                {
                    R(Color.FromArgb(31,33,41),x,y,tile,1);R(Color.FromArgb(31,33,41),x,y,1,tile);
                    if(hash<3)R(Color.FromArgb(99,92,94),x+6,y+7,3,2);
                    if(hash>4)R(Color.FromArgb(38,38,48),x+18,y+21,4,2);
                }
                else if(stage==2)
                {
                    R(Color.FromArgb(116,145,130),x,y,tile,1);R(Color.FromArgb(116,145,130),x,y,1,tile);
                    if(hash==0)R(Color.FromArgb(204,216,187),x+4,y+4,3,3);
                }
                else if(stage==3)
                {
                    R(Color.FromArgb(63,70,72),x,y,tile,1);R(Color.FromArgb(100,108,105),x,y,1,tile);
                    if(hash<3){Line(Color.FromArgb(107,114,108),x+9,y+12,x+14,y+8);Line(Color.FromArgb(107,114,108),x+20,y+26,x+25,y+22);}
                }
                else if(stage==4||stage==8)
                {
                    Color dark=stage==4?Color.FromArgb(38,40,44):Color.FromArgb(78,35,48);
                    R(dark,x,y,tile,1);R(dark,x,y,1,tile);
                    if(hash%2==0)Box(x+4,y+4,tile-8,tile-8,stage==4?Color.FromArgb(85,77,67):Color.FromArgb(105,49,61));
                }
                else if(stage==5)
                {
                    R(Color.FromArgb(76,51,44),x,y,tile,1);R(Color.FromArgb(163,111,70),x,y+1,tile,1);
                    R(Color.FromArgb(76,51,44),x+hash*3,y,1,tile);
                    if(hash==2)R(Color.FromArgb(74,48,41),x+11,y+9,3,1);
                }
                else if(stage==6)
                {
                    R(Color.FromArgb(108,122,112),x,y,tile,1);R(Color.FromArgb(108,122,112),x,y,1,tile);
                    if(hash<3)R(Color.FromArgb(123,145,117),x+9,y+10,3,2);
                }
                else
                {
                    R(Color.FromArgb(20,23,34),x,y,tile,1);R(Color.FromArgb(55,53,66),x,y+1,tile,1);
                    R(Color.FromArgb(18,20,29),x+hash*3,y,1,tile);
                }
            }
            Box(18,18,(int)m.WorldWidth-36,(int)m.WorldHeight-36,def.Accent);
        }
        private Color FloorColor(int stage,string kind)
        {
            if(stage==0)return kind=="garden"?Color.FromArgb(134,151,121):kind=="museum"?Color.FromArgb(162,162,149):Color.FromArgb(184,182,163);
            if(stage==1)return kind=="recordshop"?Color.FromArgb(93,57,60):kind=="rooftop"?Color.FromArgb(84,94,100):Color.FromArgb(67,62,70);
            if(stage==2)return kind=="service"?Color.FromArgb(92,112,108):kind=="concourse"?Color.FromArgb(178,194,175):Color.FromArgb(155,181,164);
            if(stage==3)return kind=="workshop"?Color.FromArgb(93,103,102):kind=="store"?Color.FromArgb(127,114,89):Color.FromArgb(104,111,108);
            if(stage==4)return kind=="dancefloor"?Color.FromArgb(53,54,58):kind=="backstage"?Color.FromArgb(68,57,48):Color.FromArgb(44,43,47);
            if(stage==5)return kind=="courtyard"?Color.FromArgb(128,123,108):kind=="rehearsal"?Color.FromArgb(126,83,59):Color.FromArgb(109,77,58);
            if(stage==6)return kind=="garden"?Color.FromArgb(130,152,124):kind=="stageyard"?Color.FromArgb(97,108,111):Color.FromArgb(144,143,126);
            if(stage==7)return kind=="audience"?Color.FromArgb(47,39,59):kind=="backstage"?Color.FromArgb(60,62,72):Color.FromArgb(40,36,53);
            return kind=="salon"?Color.FromArgb(101,47,62):kind=="cellar"?Color.FromArgb(60,40,52):Color.FromArgb(76,36,52);
        }
        private void ZoneDetails(GameModel m)
        {
            StageDefinition def=Catalog.Stages[Clamp(m.Stage,0,8)];
            foreach(ZoneDefinition z in def.Zones)
            {
                if(!Visible(z.X,z.Y,z.W,z.H))continue;
                Color accent=def.Accent;int zx=(int)z.X,zy=(int)z.Y,zw=(int)z.W,zh=(int)z.H;
                // In-world signage lives on floors/overhead structure; only model
                // obstacles are presented as solid walls and physical furniture.
                int tx=zx+Math.Max(12,(zw-z.Name.Length*6)/2);
                if(Visible(tx,zy+30,z.Name.Length*6,20))
                {R(Color.FromArgb(180,Ink),tx-8,zy+26,z.Name.Length*6+16,17);T(z.Name,tx,zy+31,accent,1);}
                if(m.Stage==0&&z.Kind=="museum")
                {
                    for(int y=zy+130;y<zy+zh;y+=320)if(Visible(zx,y,zw,24))
                    {
                        R(Color.FromArgb(35,0,0,0),zx,y+13,zw,38);R(Color.FromArgb(196,52,55),zx,y,zw,10);R(Color.FromArgb(241,83,68),zx,y,zw,2);
                        for(int x=zx+12;x<zx+zw-10;x+=22){R(Color.FromArgb(72,113,121),x,y-43,18,40);R(Color.FromArgb(157,188,179),x+1,y-42,16,9);R(Color.FromArgb(104,146,148),x+1,y-30,16,25);}
                        T("MASP / VAO LIVRE",zx+zw/2-48,y+21,Color.FromArgb(90,107,108),1);
                    }
                }
                else if(m.Stage==1)
                {
                    for(int y=zy+90;y<zy+zh;y+=180)if(Visible(zx,y,zw,18))
                    {
                        R(Color.FromArgb(47,37,48),zx+10,y,zw-20,12);R(Color.FromArgb(162,72,74),zx+10,y,zw-20,2);
                        T(z.Kind=="rooftop"?"LAJE / CENTRO":z.Kind=="recordshop"?"LONG PLAY / TROCAS / IMPORTADOS":"GALERIA / DISCOS / CAMISETAS",zx+28,y+4,Gold,1);
                    }
                }
                else if(m.Stage==2)
                {
                    for(int y=zy+70;y<zy+zh;y+=145)if(Visible(zx,y,zw,12))
                    {
                        R(Color.FromArgb(55,112,106),zx+12,y,zw-24,4);R(Color.FromArgb(213,199,96),zx+12,y+7,zw-24,2);
                        if(z.Kind=="service")
                        {for(int x=zx+18;x<zx+zw-10;x+=16)R(Color.FromArgb(69,83,86),x,y-11,11,9);}
                        else T("M  REPUBLICA / LINHA VERMELHA",zx+31,y-12,Color.FromArgb(40,83,78),1);
                    }
                }
                else if(m.Stage==3)
                {
                    for(int y=zy+95;y<zy+zh;y+=220)if(Visible(zx,y,zw,25))
                    {
                        R(Color.FromArgb(70,77,72),zx+25,y,zw-50,13);R(Color.FromArgb(215,177,80),zx+25,y,zw-50,2);
                        T(z.Kind=="workshop"?"CONSERTO / VALVULAS / SOLDAS":z.Kind=="store"?"PECAS / NOTAS / GARANTIA":"SANTA IFIGENIA / ELETRONICA",zx+40,y+4,Cream,1);
                    }
                }
                else if(m.Stage==4||m.Stage==8)
                {
                    int cx=zx+zw/2,cy=zy+zh/2;
                    if(Visible(cx-190,cy-150,380,300))
                    {
                        Box(cx-181,cy-141,362,282,m.Stage==8?Color.FromArgb(137,71,84):Color.FromArgb(169,91,61));
                        Box(cx-173,cy-133,346,266,m.Stage==8?Color.FromArgb(137,71,84):Color.FromArgb(79,74,68));
                        string sign=m.Stage==8?"MADAME SATA":z.Kind=="dancefloor"?"HANGAR / PISTA":z.Kind=="backstage"?"BASTIDORES":"HANGAR 110";
                        T(sign,cx-sign.Length*6,cy-104,accent,2);
                    }
                    Spotlights(zx+zw/2,zy+zh/2,accent,m.Stage==8?Gold:Cyan);
                }
                else if(m.Stage==5)
                {
                    int cx=zx+zw/2,cy=zy+zh/2;
                    if(z.Kind=="rehearsal"&&Visible(cx-180,cy-185,360,370))
                    {
                        R(Color.FromArgb(79,42,46),cx-170,cy-175,340,350);Box(cx-170,cy-175,340,350,Color.FromArgb(191,139,84));
                        Box(cx-162,cy-167,324,334,Color.FromArgb(133,79,60));T("ESTUDIO DO BIXIGA",cx-96,cy-151,Gold,2);
                        for(int x=cx-155;x<cx+154;x+=11){R(Color.FromArgb(143,83,66),x,cy-158,3,2);R(Color.FromArgb(143,83,66),x,cy+156,3,2);}
                    }
                }
                else if(m.Stage==6)
                {
                    for(int y=zy+105;y<zy+zh;y+=230)if(Visible(zx,y,zw,18))
                    {
                        R(Color.FromArgb(91,109,100),zx+20,y,zw-40,2);
                        T(z.Kind=="garden"?"VALE DO ANHANGABAU":z.Kind=="loading"?"CARGA E DESCARGA / PRODUCAO":"ACESSO DO FESTIVAL / CREDENCIAIS",zx+37,y+9,Color.FromArgb(54,75,72),1);
                    }
                }
                else if(m.Stage==7)
                {
                    for(int y=zy+90;y<zy+zh;y+=300)if(Visible(zx,y,zw,30))
                    {
                        R(Color.FromArgb(74,73,90),zx+12,y,zw-24,3);
                        for(int x=zx+16;x<zx+zw-24;x+=22){Line(Muted,x,y-14,x+16,y);Line(Muted,x+16,y-14,x,y);}
                        T(z.Kind=="deck"?"PAPITO / AO VIVO / 2001":z.Kind=="audience"?"O PUBLICO ESTA COM A BANDA":"FESTIVAL / BASTIDORES",zx+30,y+12,Gold,2);
                    }
                    Spotlights(zx+zw/2,zy+zh/2,Pink,Cyan);
                }
            }
        }
        private void Spotlights(int cx,int cy,Color c1,Color c2)
        {
            for(int i=0;i<3;i++)
            {
                int x=cx-125+i*125;int shift=(int)(Math.Sin(animateTime*.7+i)*30);
                if(!Visible(x-70,cy-170,140,320))continue;
                Point[] p={new Point(x,cy-160),new Point(x+8,cy-160),new Point(x+66+shift,cy+150),new Point(x-47+shift,cy+150)};
                g.FillPolygon(B(Color.FromArgb(14,i%2==0?c1:c2)),p);R(i%2==0?c1:c2,x,cy-164,8,4);
            }
        }
        private void SceneDressing(GameModel m)
        {
            // Flat scene dressing never advertises collision or interaction.
            // Signs, leads, paper and shoe marks populate the walkable areas;
            // all furniture and barriers still come from the physical catalog.
            foreach(ZoneDefinition z in Catalog.Stages[Clamp(m.Stage,0,8)].Zones)
            {
                if(!Visible(z.X,z.Y,z.W,z.H))continue;
                int zx=(int)z.X,zy=(int)z.Y,zw=(int)z.W,zh=(int)z.H;
                for(int n=0;n<4;n++)
                {
                    int x=zx+58+(n*83)%Math.Max(90,zw-110);
                    int y=zy+160+(n*197)%Math.Max(200,zh-230);
                    if(!Visible(x-45,y-22,90,44))continue;
                    if(m.Stage==0||m.Stage==6)
                    {
                        // Chalk, fallen leaves and a pigeon on the paving.
                        Color chalk=m.Stage==0?Color.FromArgb(128,137,129):Color.FromArgb(91,113,94);
                        if(n%2==0)T(m.Stage==0?"O SOM E DA RUA":"FEITO PELA CIDADE",x-36,y,chalk,1);
                        for(int i=0;i<7;i++)R(m.Stage==0?Color.FromArgb(155,150,111):Color.FromArgb(110,125,91),x-25+i*9,y+12+(i*7)%13,3,1);
                        int bob=reducedMotion?0:((int)(animateTime*.7+n)%2);
                        R(Color.FromArgb(92,105,105),x+15+bob,y-12,5,3);R(Color.FromArgb(197,202,187),x+18+bob,y-14,2,3);
                    }
                    else if(m.Stage==1)
                    {
                        // Flyers and worn inlaid wayfinding, not raised boxes.
                        R(Color.FromArgb(157,135,126),x,y,14,9);R(Color.FromArgb(93,61,76),x+2,y+2,10,2);R(Color.FromArgb(68,60,67),x+2,y+6,7,1);
                        T(n%2==0?"DISCOS / TROCAS":"FANZINES / CENA",x-35,y+22,Color.FromArgb(121,108,112),1);
                        R(Color.FromArgb(41,42,53),x+34,y-7,8,8);R(Color.FromArgb(94,71,80),x+36,y-5,4,4);
                    }
                    else if(m.Stage==2)
                    {
                        Color mark=Color.FromArgb(82,122,112);
                        T(z.Kind=="service"?"ACESSO TECNICO":"PLATAFORMA",x-28,y+12,mark,1);
                        Line(mark,x-15,y,x+15,y);Line(mark,x+15,y,x+10,y-4);Line(mark,x+15,y,x+10,y+4);
                        R(Color.FromArgb(187,199,177),x+27,y+9,10,6);R(Color.FromArgb(115,139,124),x+29,y+11,6,1);
                    }
                    else if(m.Stage==3||m.Stage==5)
                    {
                        Color cable=m.Stage==3?Color.FromArgb(47,59,63):Color.FromArgb(57,39,38);
                        // A laid-down cable loop and gaffer-tape label.
                        Line(cable,x-29,y-7,x-13,y-7);Line(cable,x-13,y-7,x-5,y+1);Line(cable,x-5,y+1,x-5,y+11);
                        Line(cable,x-5,y+11,x-16,y+16);Line(cable,x-16,y+16,x-27,y+10);Line(cable,x-27,y+10,x-23,y+1);
                        R(Color.FromArgb(160,140,106),x+5,y+1,21,5);T(m.Stage==3?"SOM":"GTR",x+7,y,Color.FromArgb(70,61,53),1);
                        for(int i=0;i<3;i++)R(cable,x+32+i*3,y-8+i*4,2,1);
                    }
                    else if(m.Stage==4||m.Stage==8)
                    {
                        Color paper=m.Stage==8?Color.FromArgb(157,115,107):Color.FromArgb(139,97,137);
                        R(paper,x-4,y-5,18,13);R(m.Stage==8?Color.FromArgb(86,43,61):Color.FromArgb(62,34,78),x-1,y-2,12,3);
                        R(Color.FromArgb(43,29,47),x,y+3,10,1);R(Color.FromArgb(43,29,47),x,y+5,7,1);
                        // Dance scuffs are monochrome and carry no hazard cue.
                        for(int i=0;i<5;i++)R(m.Stage==8?Color.FromArgb(118,62,75):Color.FromArgb(85,56,102),x+24+i*4,y+12+(i%2)*5,2,3);
                    }
                    else
                    {
                        Color tape=Color.FromArgb(120,112,111),lead=Color.FromArgb(17,20,30);
                        R(tape,x-8,y,16,2);R(tape,x-1,y-7,2,16);
                        Line(lead,x+13,y+10,x+32,y+10);Line(lead,x+32,y+10,x+38,y+18);
                        T("CANAL "+(n+1),x-20,y+25,Color.FromArgb(102,93,109),1);
                    }
                }
                // Background visitors gather at outer edges, without quest
                // icons or solid silhouettes that suggest a blocked corridor.
                int edgeY=zy+zh-63;
                int edgeX=zx+zw/2;
                if(Visible(edgeX-35,edgeY-22,90,40))
                {
                    Spectator(edgeX-18,edgeY,m.Stage,0);Spectator(edgeX+9,edgeY+4,m.Stage,1);
                    if(m.Stage==1||m.Stage==4||m.Stage==7||m.Stage==8)Spectator(edgeX+34,edgeY-3,m.Stage,2);
                }
            }
        }
        private void Spectator(int x,int y,int stage,int variant)
        {
            Color skin=variant==0?Color.FromArgb(161,120,102):Color.FromArgb(130,105,96);
            Color cloth=stage==0||stage==6?Color.FromArgb(91,115,102):stage==2?Color.FromArgb(70,111,113):Color.FromArgb(104,73,98);
            R(Color.FromArgb(55,0,0,0),x-4,y+4,9,2);R(Color.FromArgb(47,38,44),x-3,y-13,7,5);R(skin,x-2,y-9,5,5);
            R(cloth,x-4,y-4,9,9);R(Color.FromArgb(56,57,71),x-3,y+5,2,5);R(Color.FromArgb(56,57,71),x+2,y+5,2,5);
            int hand=reducedMotion?0:(int)(Math.Sin(animateTime*2+variant)*1.5);
            R(skin,x+5,y-2+hand,2,4);
        }
        private void Telegraphs(GameModel m)
        {
            foreach(Enemy e in m.Enemies)
            {
                if(e.Telegraph<=0)continue;
                Color warn=e.BossPhase>=3?Pink:Gold;
                int tx=(int)e.TelegraphX,ty=(int)e.TelegraphY,r=(int)e.TelegraphRadius;
                if(e.AttackPattern==0)
                {
                    if(!Visible(tx-r,ty-r,r*2,r*2))continue;
                    g.FillEllipse(B(Color.FromArgb(38,warn)),tx-r,ty-r,r*2,r*2);
                    Circle(tx,ty,r,warn,true);Line(warn,tx-6,ty,tx+6,ty);Line(warn,tx,ty-6,tx,ty+6);
                }
                else
                {
                    float dx=tx-e.X,dy=ty-e.Y,len=Math.Max(1,(float)Math.Sqrt(dx*dx+dy*dy));float nx=dx/len,ny=dy/len;
                    int reach=e.AttackPattern==2?312:260;
                    if(e.AttackPattern==2&&e.BossId==0)
                    {
                        for(int n=0;n<4;n++)for(int k=-1;k<=1;k++)
                        {double a=n*Math.PI/2+k*.12;Dotted((int)e.X,(int)e.Y,(int)(e.X+Math.Cos(a)*260),(int)(e.Y+Math.Sin(a)*260),warn);}
                    }
                    else if(e.AttackPattern==2)
                    {
                        Point[] p={new Point((int)(e.X-ny*13),(int)(e.Y+nx*13)),new Point((int)(e.X+ny*13),(int)(e.Y-nx*13)),new Point((int)(e.X+nx*reach+ny*13),(int)(e.Y+ny*reach-nx*13)),new Point((int)(e.X+nx*reach-ny*13),(int)(e.Y+ny*reach+nx*13))};
                        g.FillPolygon(B(Color.FromArgb(40,warn)),p);
                        Line(warn,(int)e.X,(int)e.Y,(int)(e.X+nx*reach),(int)(e.Y+ny*reach));
                    }
                    else
                    {
                        float angle=(float)Math.Atan2(dy,dx);
                        int count=e.Kind>=3?5+e.BossPhase*2:5;
                        for(int n=0;n<count;n++)
                        {
                            float a=angle+(n-(count-1)*.5f)*.14f;int ex=(int)(e.X+Math.Cos(a)*reach),ey=(int)(e.Y+Math.Sin(a)*reach);
                            Dotted((int)e.X,(int)e.Y,ex,ey,warn);
                        }
                    }
                }
                if(Visible(e.X-80,e.Y-48,160,25))
                {T("! "+e.AttackName,(int)e.X-60,(int)e.Y-45,warn,1);}
            }
        }
        private void Circle(int x,int y,int radius,Color c,bool dashed)
        {
            int step=radius>100?3:6;
            for(int a=0;a<360;a+=step){if(dashed&&(a/18)%2==0)continue;double r=a*Math.PI/180;R(c,x+(float)Math.Cos(r)*radius,y+(float)Math.Sin(r)*radius,2,2);}
        }
        private void Dotted(int x,int y,int ex,int ey,Color c)
        {
            float len=Distance(x,y,ex,ey);for(float d=0;d<len;d+=8){float t=d/Math.Max(1,len);R(c,x+(ex-x)*t,y+(ey-y)*t,3,3);}
        }
        private bool RequiredItem(WorldItem item,GameModel m)
        {
            foreach(Quest q in m.Quests)if(q.Id==item.QuestId)return q.Required;return false;
        }
        private void Item(WorldItem item,GameModel m)
        {
            int x=(int)item.X,y=(int)item.Y+(int)(Math.Sin(animateTime*4+item.X)*1.4);
            bool near=Distance(m.X,m.Y,item.X,item.Y)<45;bool required=RequiredItem(item,m);
            Color c=item.Secret?Pink:required?Cyan:Gold;string kind=(item.Kind??"").ToLowerInvariant();
            R(Color.FromArgb(80,0,0,0),x-7,y+8,15,3);
            if(kind.Contains("switch")||kind.Contains("panel")||kind=="power")
            {
                R(Color.FromArgb(31,40,48),x-9,y-8,19,17);Box(x-9,y-8,19,17,c);
                R(c,x-5,y-5,11,5);R(Ink,x-4,y-4,3,3);R(Gold,x+2,y+3,3,2);
            }
            else if(kind=="vinyl"||kind=="record")
            {R(Ink,x-7,y-7,15,15);Box(x-6,y-6,13,13,Muted);Box(x-4,y-4,9,9,Color.FromArgb(63,65,77));R(Pink,x-2,y-2,5,5);R(Cream,x,y,1,1);}
            else if(kind=="heal"||kind=="water")
            {R(Cyan,x-4,y-6,9,14);R(Cream,x-2,y-10,5,4);R(Cream,x-2,y,5,5);}
            else if(kind=="zine"||kind=="invite"||kind=="paper")
            {R(kind=="invite"?Gold:Pink,x-6,y-8,13,17);R(Cream,x-4,y-5,9,3);R(Ink,x-4,y,7,1);R(Ink,x-4,y+4,9,1);}
            else if(kind.Contains("door"))
            {R(Color.FromArgb(43,23,58),x-12,y-22,25,35);Box(x-12,y-22,25,35,Pink);R(Gold,x+7,y-4,2,2);T("?",x-2,y-14,Cream,1);}
            else if(kind.Contains("amp")||kind=="speaker")
            {R(Ink,x-9,y-11,19,22);Box(x-9,y-11,19,22,Muted);Box(x-5,y-5,11,11,c);R(c,x-6,y-8,3,1);}
            else if(kind=="battery"||kind=="part"||kind=="fuse"||kind=="cable")
            {R(Color.FromArgb(57,69,76),x-7,y-6,15,13);Box(x-7,y-6,15,13,c);T("+",x-2,y-3,c,1);}
            else
            {R(Color.FromArgb(69,52,68),x-9,y-6,19,15);Box(x-9,y-6,19,15,c);R(c,x-3,y-9,7,3);R(Cream,x-2,y-2,5,7);}
            if(required){R(Cyan,x-1,y-18,3,3);R(Cyan,x-2,y-17,5,1);}
            else if(item.Secret){T("?",x-2,y-20,Pink,1);}
            else T("+",x-2,y-19,Gold,1);
            if(near){int length=Math.Min(32,item.Name.Length);Label(item.Name.Substring(0,length),x,y+17,c);}
        }
        private void Label(string text,int x,int y,Color c)
        {int width=text.Length*6+8;R(Color.FromArgb(225,Ink),x-width/2,y-2,width,12);T(text,x-width/2+4,y,c,1);}
        private void NpcSprite(Npc n,GameModel m)
        {
            int x=(int)n.X,y=(int)n.Y;
            if(n.Role=="defend")
            {
                Amp(x,y,false);R(Ink,x-25,y-28,50,4);R(m.ObjectiveHP>30?Cyan:Pink,x-25,y-28,50*Clamp(m.ObjectiveHP/100,0,1),3);
                if(Distance(m.X,m.Y,n.X,n.Y)<85)Label(n.Name,x,y+21,Gold);
                T("!",x-2,y-40,Cyan,1);return;
            }
            if(n.Role=="repair")
            {
                RepairEquipment(n,m);return;
            }
            bool female=n.Role=="escort"||n.Name.StartsWith("Bia")||n.Name.StartsWith("Nina");
            Color shirt=n.Done?Color.FromArgb(93,150,119):n.Role=="escort"?Cyan:Gold;
            R(Color.FromArgb(85,0,0,0),x-7,y+7,15,4);
            R(female?Color.FromArgb(93,45,48):Color.FromArgb(68,43,45),x-5,y-16,11,female?14:6);
            R(Color.FromArgb(222,162,124),x-4,y-11,9,7);R(Ink,x-2,y-8,2,1);R(Ink,x+2,y-8,2,1);
            R(shirt,x-5,y-4,11,12);R(Color.FromArgb(45,43,61),x-4,y+8,3,6);R(Color.FromArgb(45,43,61),x+2,y+8,3,6);
            R(Cream,x-5,y+13,4,2);R(Cream,x+2,y+13,5,2);
            bool near=Distance(m.X,m.Y,n.X,n.Y)<50;
            bool mandatory=false;foreach(Quest q in m.Quests)if(q.Id==n.QuestId&&q.Required)mandatory=true;
            T(n.Done?"OK":mandatory?"!":"+",x-(n.Done?5:2),y-29,n.Done||mandatory?Cyan:Gold,1);
            if(near)Label(n.Name,x,y+20,Cream);
            if(n.Role=="escort"&&n.HP<100){R(Ink,x-13,y-22,26,3);R(n.HP>30?Cyan:Pink,x-13,y-22,26*Math.Max(0,n.HP)/100,3);}
            if(n.Role=="delivery"){R(Color.FromArgb(72,56,67),x+12,y+2,12,10);Box(x+12,y+2,12,10,Gold);R(Cream,x+16,y+4,4,5);}
        }
        private void RepairEquipment(Npc n,GameModel m)
        {
            int x=(int)n.X,y=(int)n.Y;string name=(n.Name??"").ToLowerInvariant();Color c=n.Done?Cyan:Gold;
            R(Color.FromArgb(75,0,0,0),x-15,y+9,31,4);
            if(name.Contains("roda")||name.Contains("carrinho")||name.Contains("case"))
            {
                R(Color.FromArgb(65,58,72),x-13,y-12,27,23);Box(x-13,y-12,27,23,Muted);
                R(c,x-9,y-7,19,2);R(Cream,x-2,y-10,4,5);R(Ink,x-13,y+8,7,7);R(Ink,x+7,y+8,7,7);
                R(n.Done?Cyan:Pink,x-11,y+10,3,3);R(Muted,x+9,y+10,3,3);
            }
            else if(name.Contains("amp")||name.Contains("retorno")||name.Contains("monitor"))Amp(x,y,!n.Done);
            else
            {
                R(Color.FromArgb(52,67,74),x-15,y-10,31,21);Box(x-15,y-10,31,21,Muted);
                for(int k=0;k<3;k++){R(Cream,x-10+k*9,y-6,6,8);R(Ink,x-8+k*9,y-4,1,3);}
                R(c,x-10,y+6,6,2);Line(Color.FromArgb(37,39,46),x+15,y+4,x+23,y+10);Line(Color.FromArgb(37,39,46),x+23,y+10,x+30,y+7);
            }
            if(n.Done)T("OK",x-5,y-31,Cyan,1);
            else
            {
                // Pixel spanner identifies equipment, never a human portrait.
                Line(Gold,x-6,y-24,x+2,y-32);R(Gold,x-8,y-25,4,4);R(Gold,x,y-34,5,2);R(Gold,x+3,y-33,2,4);
                if(n.Id==m.RepairTargetId){R(Ink,x-18,y-19,36,4);R(Cyan,x-18,y-19,36*Clamp(m.RepairProgress/GameModel.RepairDuration,0,1),3);}
            }
            if(Distance(m.X,m.Y,n.X,n.Y)<57)Label(n.Name,x,y+20,c);
        }
        private void EnemySprite(Enemy e,GameModel m)
        {
            bool boss=e.Kind>=3||e.BossId>=0;int kind=boss?e.BossId:e.Kind;
            int x=(int)e.X,y=(int)e.Y;int frame=(int)(animateTime*8+e.Phase)%2;
            Rival(x,y,kind,boss,frame,e.Slow>0);
            int width=boss?64:28;
            if(boss||e.HP<e.MaxHP)
            {
                R(Ink,x-width/2,y-(boss?48:28),width,4);
                R(e.Invulnerable?Muted:e.Slow>0?Cyan:boss?Gold:Pink,x-width/2,y-(boss?48:28),width*Clamp(e.HP/Math.Max(1,e.MaxHP),0,1),3);
            }
            if(e.Invulnerable){Box(x-(boss?20:10),y-(boss?36:20),boss?40:20,boss?58:36,Color.FromArgb(104,137,166));}
            if(boss){Label(e.Name+" / FASE "+e.BossPhase,x,y-63,Cream);}
        }
        private void Rival(int x,int y,int kind,bool boss,int frame,bool slowed)
        {
            int s=boss?2:1;
            Color suit=boss?kind==0?Color.FromArgb(58,139,152):kind==1?Color.FromArgb(130,67,161):Cream:kind==0?Color.FromArgb(172,59,77):kind==1?Color.FromArgb(37,38,51):Color.FromArgb(53,113,142);
            if(slowed)suit=Color.FromArgb(88,177,184);
            Color skin=Color.FromArgb(215,162,125),hair=kind==0?Color.FromArgb(65,45,39):kind==1?Color.FromArgb(35,32,39):Color.FromArgb(98,62,43);
            int body=kind==1?14:10;
            R(Color.FromArgb(75,0,0,0),x-8*s,y+8*s,17*s,4*s);
            R(hair,x-4*s,y-17*s,9*s,6*s);R(skin,x-4*s,y-12*s,9*s,8*s);
            if(kind==1){R(Ink,x-5*s,y-11*s,11*s,3*s);R(Muted,x-3*s,y-11*s,2*s,s);}
            else{R(Ink,x-2*s,y-10*s,s,s);R(Ink,x+2*s,y-10*s,s,s);}
            R(suit,x-body/2*s,y-4*s,body*s,13*s);
            R(Color.FromArgb(39,40,53),x-4*s,y+9*s,3*s,(6+frame)*s);R(Color.FromArgb(39,40,53),x+2*s,y+9*s,3*s,(7-frame)*s);
            R(Ink,x-5*s,y+(15+frame)*s,5*s,2*s);R(Ink,x+2*s,y+(16-frame)*s,5*s,2*s);
            if(kind==0)
            {
                if(boss){R(Color.FromArgb(42,78,91),x-3*s,y-s,7*s,10*s);R(Ink,x-4*s,y-5*s,9*s,2*s);}
                R(skin,x+5*s,y+2*s,3*s,4*s);R(Color.FromArgb(47,41,51),x+7*s,y+s,9*s,11*s);Box(x+7*s,y+s,9*s,11*s,Muted);
                R(Gold,x-5*s,y+2*s,2*s,2*s);
            }
            else if(kind==1)
            {
                R(Gold,x-body/2*s,y-2*s,4*s,3*s);R(Color.FromArgb(167,122,76),x+3*s,y-s,11*s,15*s);R(Cream,x+4*s,y+s,9*s,11*s);
                R(Ink,x+6*s,y+4*s,5*s,s);R(Ink,x+6*s,y+7*s,5*s,s);
            }
            else
            {
                if(boss){R(Pink,x,y-3*s,2*s,9*s);R(skin,x+5*s,y,3*s,3*s);R(Color.FromArgb(170,171,172),x+8*s,y-3*s,9*s,8*s);R(Ink,x+15*s,y-4*s,3*s,10*s);}
                else
                {
                    R(Ink,x-6*s,y-13*s,2*s,8*s);R(Ink,x+5*s,y-13*s,2*s,8*s);R(Ink,x-5*s,y-16*s,11*s,2*s);
                    R(Gold,x+6*s,y+2*s,6*s,8*s);R(Ink,x+7*s,y+4*s,3*s,2*s);
                    Line(Color.FromArgb(42,33,42),x+7*s,y+10*s,x+3*s,y+15*s);
                }
            }
            if(boss&&kind==0){R(Ink,x-7*s,y-13*s,3*s,8*s);R(Ink,x+5*s,y-13*s,3*s,8*s);R(Color.FromArgb(54,41,39),x-3*s,y-7*s,7*s,4*s);}
        }
        private void Hud(GameModel m)
        {
            R(Ink,0,0,640,48);R(Pink,0,46,640,2);T("SUPLA",12,7,Gold,2);
            T(Titles[Clamp(m.Stage,0,8)],92,8,Cream,1);T("PONTOS "+m.Score,493,8,Cyan,1);
            T("ENERGIA",12,28,Muted,1);R(Color.FromArgb(45,51,69),62,27,137,9);
            R(m.HP>m.MaxHP*.3f?Cyan:Pink,63,28,135*Clamp(m.HP/Math.Max(1,m.MaxHP),0,1),7);T(((int)m.HP).ToString(),205,28,Cream,1);
            Ability("ESQUIVA",245,27,m.DashCooldown,1.65f,Cyan,m.Carrying);Ability("PULSO",365,27,m.PulseCooldown,5.5f,Gold,m.Carrying);
            T("ATO "+m.Act+"/3",493,28,Cream,1);T("FAS "+m.Fans,560,28,Muted,1);
            R(Ink,0,360,640,40);R(Cyan,0,360,640,1);
            string focusedQuestId="";
            if(!String.IsNullOrEmpty(m.RepairTargetId))foreach(Npc target in m.Npcs)if(target.Id==m.RepairTargetId){focusedQuestId=target.QuestId;break;}
            if(String.IsNullOrEmpty(focusedQuestId)&&m.Carrying)focusedQuestId=m.CarriedQuestId;
            Quest current=null;
            if(!String.IsNullOrEmpty(focusedQuestId))foreach(Quest q in m.Quests)if(q.Id==focusedQuestId&&q.Active&&!q.Done){current=q;break;}
            if(current==null)foreach(Quest q in m.Quests)if(q.Active&&q.Required&&!q.Done){current=q;break;}
            string icon=current==null||current.Required?"[!]":current.Secret?"[?]":"[+]";
            string objective=current==null?m.Status:(icon+" "+current.Name+" - "+QuestCounter(current));
            if(objective.Length>78)objective=objective.Substring(0,75)+"...";
            bool waiting=current==null&&!m.ReadyToExit()&&!m.RhythmMode;
            if(waiting)Wrap(m.Status,12,367,500,Cream,1,12);else T(objective,12,368,current!=null&&!current.Required?Gold:Cream,1);
            float min=Catalog.Stages[Clamp(m.Stage,0,8)].MinSeconds;
            string active=m.Time<min?"FALTAM "+Clock(min-m.Time):"TEMPO OK";T(active,528,368,Gold,1);
            if(!waiting)T(m.Carrying?"F ENTREGAR  G APOIAR A CARGA  WASD MOVER  J MISSOES  P PAUSA":"F INTERAGIR  ESPACO ESQUIVA  R PULSO  J MISSOES  B RIVAIS  P PAUSA",12,386,Muted,1);
            if(m.Combo>1)T("X"+(1+Math.Min(4,m.Combo/5)),599,386,Pink,1);
            Enemy boss=null;foreach(Enemy e in m.Enemies)if(e.Kind>=3){boss=e;break;}
            if(boss!=null)
            {
                Panel(166,103,308,29,Pink);T(boss.Name+" / FASE "+boss.BossPhase,176,109,Cream,1);
                R(Color.FromArgb(56,48,67),176,122,226,3);R(boss.Invulnerable?Muted:Pink,176,122,226*Clamp(boss.HP/Math.Max(1,boss.MaxHP),0,1),3);
                T(boss.Invulnerable?"GUARDA":"ATAQUE!",414,119,boss.Invulnerable?Muted:Gold,1);
            }
            ObjectivePointer(m);
        }
        private static string Clock(float seconds){int s=Math.Max(0,(int)seconds);return(s/60).ToString("00")+":"+(s%60).ToString("00");}
        private void Ability(string label,int x,int y,float remaining,float duration,Color color,bool blocked)
        {
            T(label,x,y,Muted,1);R(Color.FromArgb(44,49,66),x+49,y-1,54,9);
            R(blocked?Muted:color,x+50,y,52*(1-Clamp(remaining/duration,0,1)),7);
            if(blocked)T("BLOQ.",x+60,y,Ink,1);else if(remaining<=0)T("OK",x+70,y,Ink,1);
        }
        private void ObjectivePointer(GameModel m)
        {
            if(m.State!=GameState.Playing||m.FocusX<=0&&m.FocusY<=0)return;
            float sx=m.FocusX-cameraX,sy=m.FocusY-cameraY+48;
            if(sx>20&&sx<620&&sy>66&&sy<342)return;
            float cx=Clamp(sx,21,619),cy=Clamp(sy,68,338);
            int x=(int)cx,y=(int)cy;R(Ink,x-7,y-7,15,15);Box(x-7,y-7,15,15,Gold);T("!",x-2,y-3,Gold,1);
            if(sx<20)T("<",x-15,y-3,Gold,1);else if(sx>620)T(">",x+10,y-3,Gold,1);
            else if(sy<66){Line(Gold,x-3,y-11,x,y-14);Line(Gold,x,y-14,x+3,y-11);}
            else {Line(Gold,x-3,y+11,x,y+14);Line(Gold,x,y+14,x+3,y+11);}
        }
        private void Minimap(GameModel m)
        {
            const int px=523,py=270,w=105,h=62;Panel(px-4,py-4,w+9,h+30,Cyan);
            float sx=w/Math.Max(1,m.WorldWidth),sy=h/Math.Max(1,m.WorldHeight);
            foreach(ZoneDefinition z in Catalog.Stages[Clamp(m.Stage,0,8)].Zones)
                R(FloorColor(m.Stage,z.Kind),px+z.X*sx,py+z.Y*sy,Math.Max(1,z.W*sx),Math.Max(1,z.H*sy));
            foreach(Obstacle o in m.Obstacles)if(o.Solid)
                R(Color.FromArgb(32,38,49),px+o.X*sx,py+o.Y*sy,Math.Max(1,o.W*sx),Math.Max(1,o.H*sy));
            Box(px+(int)(cameraX*sx),py+(int)(cameraY*sy),Math.Max(1,(int)(640*sx)),Math.Max(1,(int)(312*sy)),Muted);
            int fx=px+(int)(m.FocusX*sx),fy=py+(int)(m.FocusY*sy),vx=px+(int)(m.X*sx),vy=py+(int)(m.Y*sy);
            Box(fx-2,fy-2,5,5,Gold);R(Cyan,vx-2,vy,5,1);R(Cyan,vx,vy-2,1,5);
            T("+ VOCE",px+3,py+h+4,Cyan,1);T("[] OBJETIVO",px+3,py+h+15,Gold,1);
        }
        private void MissionFeedback(GameModel m)
        {
            if(m.State!=GameState.Playing||m.RhythmMode)return;
            if(m.Carrying)
            {
                Panel(12,141,406,48,Gold);string cargo="LEVANDO: "+m.CarriedItem.Name;
                if(cargo.Length>62)cargo=cargo.Substring(0,59)+"...";
                T(cargo,23,149,Cream,1);
                Npc target=m.DeliveryTarget;string destination=target==null?"SIGA O OBJETIVO AMARELO NO MAPA":"ENTREGUE PARA "+target.Name;
                if(destination.Length>62)destination=destination.Substring(0,59)+"...";
                T(destination,23,163,Gold,1);T("F ENTREGAR / G APOIAR / MAOS OCUPADAS: SEM ATAQUES.",23,177,Muted,1);
            }
            if(m.DefensePaused)
            {
                Panel(90,196,460,37,Gold);T("A EQUIPE PRECISA DE AJUDA",101,203,Gold,1);
                Wrap(m.DefensePauseReason,101,216,438,Cream,1,10);
            }
            if(!String.IsNullOrEmpty(m.RepairTargetId))
            {
                Panel(137,292,367,32,Cyan);T("SEGURE F ATE TERMINAR O REPARO",149,299,Cream,1);
                R(Color.FromArgb(48,58,74),149,313,341,4);R(Cyan,149,313,341*Clamp(m.RepairProgress/GameModel.RepairDuration,0,1),4);
                T(((int)(Clamp(m.RepairProgress/GameModel.RepairDuration,0,1)*100))+"%",465,299,Gold,1);
            }
        }
        private string QuestCounter(Quest q)
        {
            if(q.Type=="sequence"||q.Type=="switch")
            {string[] order={"SOL","RAIO","LUA"};return q.Current>=q.Target?"PRONTO":"PROXIMO: "+order[q.Current%3];}
            if(q.Type=="circuit")return q.Current>=q.Target?"ROTA PRONTA":"PONTO "+(q.Current+1)+" DE "+q.Target;
            if(q.Type=="repair")return q.Current+"/"+q.Target+" REPAROS";
            if(q.Type=="delivery")return q.Current+"/"+q.Target+" ENTREGAS";
            if(q.Type=="escort")return q.Done?"CHEGOU":"ACOMPANHE";
            if(q.Type=="defend"||q.Type=="survive")return q.Current+"/"+q.Target+" SEG";
            return q.Current+" / "+q.Target;
        }
        private string QuestInstruction(Quest q)
        {
            if(q.Type=="delivery")return "Pegue com F e entregue com F a pessoa indicada. G apoia a carga para liberar as maos e voltar a lutar.";
            if(q.Type=="repair")return "Aproxime-se do equipamento e segure F. Se soltar, o reparo pausa; voce pode continuar depois.";
            if(q.Type=="sequence"||q.Type=="switch")return "Ative os paineis na ordem: SOL > RAIO > LUA. O indicador mostra qual deve ser acionado agora.";
            if(q.Type=="circuit")return "Passe pelos pontos na ordem indicada. Siga o objetivo amarelo no mapa: cada ponto e marcado quando voce chega perto.";
            if(q.Type=="escort")return "Converse com a pessoa e acompanhe o caminho. Ela espera se voce se afastar. Proteja-a dos rivais.";
            return q.Description;
        }
        private void Interaction(GameModel m)
        {
            if(m.State!=GameState.Playing||String.IsNullOrEmpty(m.InteractionPrompt)||m.RhythmMode)return;
            int shake=m.PromptShake>0&&!reducedMotion?(int)(Math.Sin(time*70)*3):0;
            int bob=reducedMotion?0:(int)(Math.Sin(time*5)*1.5);
            string prompt=m.InteractionPrompt;
            if(prompt.Length>74)prompt=prompt.Substring(0,71)+"...";
            int width=Math.Min(600,prompt.Length*6+29);int x=(640-width)/2+shake,y=328+bob;
            Panel(x,y,width,22,((int)(animateTime*3)%2)==0?Gold:Pink);T(prompt,x+12,y+8,Cream,1);
        }
        private void Dim(){R(Color.FromArgb(224,10,12,23),0,0,640,400);}
        private void Rhythm(GameModel m)
        {
            Panel(74,142,492,151,Pink);T("ACERTE O REFRAO!",160,157,Gold,3);
            T("APERTE F OU ESPACO QUANDO A BARRA PASSAR NO CENTRO",176,187,Cream,1);
            R(Color.FromArgb(46,53,73),108,216,424,24);R(Color.FromArgb(47,109,103),226,216,187,24);Box(226,216,187,24,Cyan);
            R(Cream,319,211,2,34);int mark=108+(int)(m.BeatPhase*424);R(Gold,mark-2,209,5,38);
            string status=m.RhythmTime<0?"PREPARE...":("ACERTOS "+m.RhythmHits+"/8   BATIDA "+Math.Min(12,m.RhythmBeat+1)+"/12");
            T(status,211,257,Cyan,1);T("SE NAO CONSEGUIR, VOCE PODE TENTAR DE NOVO.",182,277,Muted,1);
        }
        private void Header(string title,string subtitle)
        {
            R(Color.FromArgb(23,27,43),0,0,640,49);R(Pink,0,46,640,3);
            T(title,22,11,Cream,2);T(subtitle,23,34,Cyan,1);
        }
        private void Title(GameModel m)
        {
            // A screen-printed tour poster, with a living city behind the band.
            R(Color.FromArgb(24,27,44),0,0,640,400);
            for(int i=0;i<18;i++)
            {
                int x=i*39-12;int h=44+(i*43)%117;R(Color.FromArgb(29,35,53),x,400-h,32,h);
                for(int xx=x+5;xx<x+28;xx+=8)for(int yy=407-h;yy<395;yy+=10)if((xx+yy+i)%4!=0)R(Color.FromArgb(61,70,86),xx,yy,3,4);
            }
            R(Pink,26,29,3,329);for(int i=0;i<9;i++){int y=49+i*34;R(Ink,23,y,9,9);Box(23,y,9,9,i==8?Pink:Cyan);}
            int offset=reducedMotion?0:(int)(Math.Sin(time*.8)*2);
            T("UMA AVENTURA PUNK EM SAO PAULO",53,34,Muted,1);
            T("SUPLA",52,64+offset,Gold,9);R(Pink,54,138,368,3);
            T("PAPITO EM SAO PAULO",55,153,Cream,3);T("A CAMINHO DO GRANDE SHOW",56,181,Cyan,1);
            Panel(54,206,363,73,Pink);
            Wrap("Sao Paulo, 2001. O Concreto e Distorcao esta no cartaz, mas a van quebrou e a Trava-Som quer nosso horario. Reuna a banda. A cidade vai ouvir esse rock!",66,219,337,Cream,1,12);
            Player(520,243+(int)(Math.Sin(animateTime*2)*2),0,true,4);
            T("8 CAPITULOS + 1 ROTA SECRETA",55,294,Gold,1);
            if(reducedMotion||(int)(time*2)%2==0)T("ENTER  INICIAR CAMPANHA",55,315,Cream,2);
            T("O OPCOES   B RIVAIS   C CREDITOS   F11 TELA CHEIA",55,351,Muted,1);
            T("WASD: MOVER / MOUSE: MIRAR / CLIQUE: TOCAR",55,375,Muted,1);T("V4.2",597,385,Muted,1);
        }
        private void Select(GameModel m)
        {
            Header("CAPITULOS", "SAO PAULO / 2001 / A CIDADE NO VOLUME MAXIMO");
            SelectedStage=Clamp(SelectedStage,0,8);
            for(int i=0;i<9;i++)
            {
                bool open=i==8?m.Save.SecretUnlocked:i<m.Save.Unlocked;bool sel=i==SelectedStage;
                int y=62+i*30;Panel(21,y,371,27,sel?Gold:open?Cyan:Muted);
                if(sel){R(Color.FromArgb(38,Gold),25,y+1,366,25);T(">",383+(int)(Math.Sin(animateTime*5)*2),y+10,Gold,1);}
                T(i==8?"?":(i+1).ToString("00"),32,y+9,open?Gold:Muted,1);
                T(open?Titles[i]:i==8?"LOCAL SECRETO":"CAPITULO BLOQUEADO",61,y+5,open?Cream:Muted,1);
                string subtitle=open?Destinations[i]:i==8?"AJUDE OS CONTATOS PARA DESCOBRIR O LOCAL":"CONCLUA O CAPITULO ANTERIOR";
                T(subtitle,61,y+16,Muted,1);
                if(open)for(int j=0;j<3;j++)Star(344+j*14,y+12,j<m.Save.BestStars[i]?Gold:Color.FromArgb(60,66,85));
                else T("X",374,y+10,Muted,1);
            }
            int selected=SelectedStage;Panel(407,63,213,269,selected==8?Pink:Cyan);
            Poster(selected,425,86,176,114);
            string name=selected==8&&!m.Save.SecretUnlocked?"LOCAL SECRETO":Titles[selected];
            Wrap(name,423,219,179,Gold,1,12);
            Wrap(selected==8&&!m.Save.SecretUnlocked?"Ajude os contatos da cidade para descobrir este lugar.":Destinations[selected],423,251,179,Cream,1,12);
            T("3 ATOS / MAPA AMPLO",423,301,Muted,1);
            T("SETAS OU 1-9  ESCOLHER / ENTER JOGAR / ESC VOLTAR",23,349,Cream,1);
            T("O OPCOES  B RIVAIS  /  FAS "+m.Save.TotalFans+"  /  SHOWS "+m.Save.TotalWins,23,371,Muted,1);
            T("BOM SHOW, PAPITO!",23,388,Cyan,1);
        }
        private void Poster(int stage,int x,int y,int width,int height)
        {
            R(FloorColor(stage,""),x,y,width,height);Box(x,y,width,height,Catalog.Stages[stage].Accent);
            if(stage==0)
            {
                R(Color.FromArgb(208,55,58),x+16,y+26,width-32,8);R(Color.FromArgb(208,55,58),x+18,y+32,8,39);R(Color.FromArgb(208,55,58),x+width-26,y+32,8,39);
                R(Color.FromArgb(69,113,128),x+29,y+35,width-58,16);for(int xx=x+33;xx<x+width-35;xx+=9)R(Color.FromArgb(159,194,186),xx,y+37,5,12);
                T("MASP",x+width/2-12,y+75,Ink,1);
            }
            else if(stage==2)
            {
                R(Color.FromArgb(48,105,100),x+8,y+17,width-16,14);T("M REPUBLICA",x+17,y+21,Cream,1);
                for(int i=0;i<6;i++){R(Color.FromArgb(47,62,68),x+8+i*27,y+46,23,33);R(Cream,x+11+i*27,y+49,17,11);}
                R(Gold,x+8,y+85,width-16,2);
            }
            else if(stage==4||stage==8)
            {
                for(int xx=x+4;xx<x+width-3;xx+=8){R(stage==8?Color.FromArgb(110,38,62):Color.FromArgb(80,30,91),xx,y+5,4,height-10);}
                string sign=stage==8?"MADAME SATA":"HANGAR 110";T(sign,x+(width-sign.Length*12)/2,y+32,stage==8?Gold:Pink,2);
                T("AO VIVO",x+width/2-21,y+64,Cyan,1);
            }
            else if(stage==5)
            {
                for(int yy=y+5;yy<y+height-4;yy+=7)R(Color.FromArgb(87,54,43),x+4,yy,width-8,1);
                R(Color.FromArgb(79,41,48),x+29,y+22,width-58,67);Drum(x+width/2,y+62);T("ENSAIO",x+width/2-18,y+96,Gold,1);
            }
            else if(stage==7)
            {
                R(Ink,x+22,y+18,width-44,38);T("PAPITO",x+width/2-36,y+27,Gold,2);
                for(int i=0;i<4;i++){int bx=x+25+i*40;Line(Pink,bx,y+60,bx-12,y+95);Line(Cyan,bx,y+60,bx+15,y+95);}
            }
            else
            {
                string sign=stage==1?"GALERIA":stage==3?"OFICINA":"ANHANGABAU";
                R(Ink,x+15,y+19,width-30,19);T(sign,x+(width-sign.Length*6)/2,y+25,Catalog.Stages[stage].Accent,1);
                for(int i=0;i<4;i++){R(Color.FromArgb(44,51,60),x+14+i*40,y+48,30,41);R(Catalog.Stages[stage].Accent,x+14+i*40,y+48,30,4);}
            }
        }
        private void Settings(GameModel m)
        {
            Header("OPCOES", "AJUSTE O JOGO DO SEU JEITO");
            string[] names={"DIFICULDADE","MUSICA","EFEITOS SONOROS","MOVIMENTO DA TELA"};
            string[] values={new string[]{"FACIL","NORMAL","DIFICIL"}[Clamp(m.Save.Difficulty,0,2)],m.Save.Music?Percent(m.Save.MusicVolume):"DESLIGADA",m.Save.Sound?Percent(m.Save.SfxVolume):"DESLIGADOS",m.Save.ReducedMotion?"REDUZIDO":"NORMAL"};
            SettingIndex=Clamp(SettingIndex,0,3);
            string[] hints={"Vale a partir da proxima tentativa.","Setas ajustam o volume. Enter liga ou desliga.","Setas ajustam o volume. Enter liga ou desliga.","Reduz animacoes, tremores e movimento da camera."};
            for(int i=0;i<4;i++)
            {
                int y=72+i*61;Panel(42,y,556,52,i==SettingIndex?Gold:Muted);T(names[i],59,y+11,Cream,1);
                T(values[i],437,y+11,i==SettingIndex?Gold:Cyan,1);T(hints[i],59,y+33,Muted,1);
                if(i==1||i==2)
                {
                    float v=i==1?m.Save.MusicVolume:m.Save.SfxVolume;bool enabled=i==1?m.Save.Music:m.Save.Sound;
                    R(Color.FromArgb(47,53,72),320,y+10,102,7);R(enabled?Cyan:Muted,321,y+11,100*Clamp(v,0,1),5);
                }
            }
            T("CIMA / BAIXO: ESCOLHER   ESQUERDA / DIREITA: AJUSTAR",43,346,Cream,1);
            T("ENTER: ALTERAR   ESC: VOLTAR",43,370,Cream,1);
        }
        private static string Percent(float v){return((int)Math.Round(Clamp(v,0,1)*100))+"%";}
        private void Bestiary(GameModel m)
        {
            Header("QUEM E A TRAVA-SOM?", "CONHECA OS RIVAIS E APRENDA A ENFRENTA-LOS");
            int selected=((JournalScroll%6)+6)%6;
            for(int i=0;i<6;i++)
            {
                int y=65+i*45;bool boss=i>=3;string name=boss?Catalog.Bosses[i-3].Name:Catalog.Enemies[i].Name;
                Color c=boss?Catalog.Bosses[i-3].Color:Catalog.Enemies[i].Color;
                Panel(19,y,204,39,selected==i?Gold:c);T(boss?"CHEFE":"EQUIPE",31,y+7,Muted,1);
                Wrap(name,31,y+21,184,selected==i?Cream:c,1,9);
            }
            bool chosenBoss=selected>=3;int kind=chosenBoss?selected-3:selected;
            string title=chosenBoss?Catalog.Bosses[kind].Name:Catalog.Enemies[kind].Name;
            string role=chosenBoss?Catalog.Bosses[kind].Role:Catalog.Enemies[kind].Role;
            string motivation=chosenBoss?Catalog.Bosses[kind].Motivation:Catalog.Enemies[kind].Motivation;
            string look=chosenBoss?Catalog.Bosses[kind].Look:Catalog.Enemies[kind].Look;
            string advice=chosenBoss?Catalog.Bosses[kind].Advice:Catalog.Enemies[kind].Advice;
            Color color=chosenBoss?Catalog.Bosses[kind].Color:Catalog.Enemies[kind].Color;
            Panel(237,65,383,270,color);Wrap(title,251,78,290,Cream,2,18);Wrap(role,252,117,254,color,1,10);
            Rival(579,120,kind,chosenBoss,(int)(animateTime*3)%2,false);
            int y0=Wrap("O QUE ELE QUER: "+motivation,252,156,350,Cream,1,11);
            y0=Wrap("COMO RECONHECER: "+look,252,y0+11,350,Muted,1,11);
            Wrap("COMO ENFRENTAR: "+advice,252,y0+11,350,Gold,1,11);
            T("SETAS ESCOLHER  /  ESC OU B VOLTAR",23,356,Cream,1);
            T("LEIA O MOVIMENTO. ESPERE A ABERTURA. RESPONDA COM UM ACORDE.",23,382,Muted,1);
        }
        private void Credits()
        {
            Header("CREDITOS", "UMA AVENTURA INDEPENDENTE EM SAO PAULO");
            T("SUPLA: PAPITO EM SAO PAULO",34,73,Gold,3);
            int y=Wrap("Uma tour punk por Sao Paulo, em 2001. Do vao livre ao ultimo acorde, a banda atravessa a cidade para fazer o Concreto e Distorcao acontecer.",37,121,560,Cream,1,13);
            y=Wrap("Personagens, cenarios, trilha e efeitos foram criados para este jogo. A campanha acompanha uma banda pela cidade, dos primeiros preparativos ao ultimo acorde.",37,y+18,560,Muted,1,13);
            y=Wrap("Uma homenagem ao rock e a quem faz a cena acontecer: bandas, tecnicos, lojistas, produtores e publico. A historia e seus conflitos sao ficticios.",37,y+18,560,Muted,1,13);
            Wrap("Obrigado por jogar e por apoiar a musica independente. Que o proximo show tenha muita gente, equipamento funcionando e um bom lugar para todo mundo.",37,y+18,560,Muted,1,13);
            T("ESC / ENTER  VOLTAR",37,379,Cyan,1);
        }
        private void Pause(GameModel m)
        {
            Dim();Panel(115,54,410,293,Pink);T("PAUSA",196,75,Gold,3);
            T("P / ESC  VOLTAR AO JOGO",144,123,Cream,1);T("J  DIARIO E OBJETIVOS",144,145,Cream,1);
            T("B  CONHECER A TRAVA-SOM",144,167,Cream,1);T("O  CONFIGURACOES",144,189,Cream,1);
            T("M  LIGAR OU DESLIGAR OS EFEITOS",144,211,Cream,1);T("BACKSPACE  ESCOLHER CAPITULO",144,233,Cream,1);
            Wrap("O jogo esta pausado. Volte quando estiver pronto. Use F11 para entrar ou sair da tela cheia.",144,272,354,Muted,1,12);
            T("TEMPO JOGADO NESTE CAPITULO: "+Clock(m.Time),144,326,Cyan,1);
        }
        private void Journal(GameModel m)
        {
            Dim();Panel(25,18,590,365,Cyan);T("MISSOES",45,34,Gold,2);
            T(Titles[Clamp(m.Stage,0,8)]+" / ATO "+m.Act,45,57,Muted,1);
            List<Quest> active=new List<Quest>();foreach(Quest q in m.Quests)if(q.Active&&!q.Done)active.Add(q);
            int visible=3;JournalScroll=Clamp(JournalScroll,0,Math.Max(0,active.Count-visible));
            int y=81;
            if(active.Count==0)T("OBJETIVOS CONCLUIDOS. AGUARDE A EQUIPE OU EXPLORE O MAPA.",45,y,Cyan,1);
            for(int i=JournalScroll;i<Math.Min(active.Count,JournalScroll+visible);i++)
            {
                Quest q=active[i];Color c=q.Required?Cyan:q.Secret?Pink:Gold;Panel(43,y,550,73,c);
                T(q.Required?"[!] OBRIGATORIA":q.Secret?"[?] SEGREDO":"[+] OPCIONAL",55,y+7,c,1);
                T(QuestCounter(q),426,y+7,c,1);T(q.Name,55,y+20,Cream,1);
                int after=Wrap(QuestInstruction(q),55,y+33,521,Muted,1,10);
                string reward="RECOMPENSA: "+q.Reward;if(reward.Length>86)reward=reward.Substring(0,83)+"...";
                T(reward,55,Math.Min(y+61,after+2),c,1);y+=79;
            }
            if(active.Count>visible)T("SETAS ROLAR "+(JournalScroll+1)+"-"+Math.Min(active.Count,JournalScroll+visible)+" / "+active.Count,45,324,Gold,1);
            int completed=0;foreach(Quest q in m.Quests)if(q.Done)completed++;
            T("NESTE CAPITULO, VOCE JA CONCLUIU "+completed+" MISSOES.",45,343,Muted,1);
            T("J / ESC: VOLTAR   [!] OBRIGATORIA   [+] OPCIONAL",45,366,Cream,1);
        }
        private void Results(GameModel m,bool defeated)
        {
            Dim();Panel(89,41,462,314,defeated?Pink:Gold);
            T(defeated?"HORA DE RESPIRAR":"CAPITULO CONCLUIDO!",defeated?146:110,61,defeated?Pink:Gold,3);
            T(Titles[Clamp(m.Stage,0,8)],114,94,Muted,1);Player(319,142,0,!defeated,2);
            T("PONTOS  "+m.Score,125,190,Cream,1);T("FAS  "+m.Fans,383,190,Cyan,1);
            T("TEMPO JOGADO "+Clock(m.Time),125,211,Muted,1);
            if(defeated)
            {
                Wrap("Respire, releia o diario e tente novamente. Seus capitulos desbloqueados e recordes continuam salvos. A banda esta com voce.",124,242,390,Cream,1,12);
                T("ENTER / T  TENTAR O CAPITULO NOVAMENTE",124,318,Gold,1);
            }
            else
            {
                for(int i=0;i<3;i++)Star(294+i*24,242,i<m.Stars?Gold:Muted);
                Wrap(m.Stage==8?"Voce encontrou uma outra voz da cidade. O convite era uma corrente de favores, e a cena ganhou um show secreto.":"A equipe terminou o trabalho por aqui. Guarde o equipamento e siga em frente: a proxima parada esta liberada!",124,265,390,Cream,1,12);
                T("ENTER  PROXIMO CAPITULO",124,320,Gold,1);
            }
            T("ESC  ESCOLHER CAPITULO",124,340,Muted,1);
        }
        private void Victory(GameModel m)
        {
            Dim();for(int i=0;i<64;i++){int x=(i*97+31)%640,y=((int)(animateTime*20)+i*41)%400;R(i%3==0?Gold:i%3==1?Pink:Cyan,x,y,2,4);}
            T("SAO PAULO",142,36,Cream,6);T("VIROU ROCK!",121,90,Gold,6);Player(320,213,0,true,4);
            T("NINGUEM TOCA SOZINHO",145,281,Cyan,3);
            Wrap("A banda ocupou o palco e Sao Paulo fez o coro. O Concreto e Distorcao virou a noite. Do MASP ao ultimo acorde, essa cidade nunca mais vai soar igual. C'mon Kids!",88,319,465,Cream,1,12);
            T("ENTER REVISITAR CAPITULOS / BUSCAR ESTRELAS E O CONVITE ROXO",88,380,Gold,1);
        }
        private void Cutscene(GameModel m)
        {
            StageDefinition stage=Catalog.Stages[Clamp(m.Stage,0,8)];
            SceneDefinition scene=stage.Scenes.Count>0?stage.Scenes[Clamp(m.SceneFrame,0,stage.Scenes.Count-1)]:new SceneDefinition{Title=stage.Name,Location=stage.Name,Text=m.CutsceneText,Year="2001",Art=stage.Theme,Speaker="Narrador",Shot="wide"};
            R(Ink,0,0,640,400);T("SAO PAULO / "+scene.Year,23,14,Gold,1);
            string loc=scene.Location.Length>57?scene.Location.Substring(0,54)+"...":scene.Location;T(loc,23,30,Muted,1);
            GraphicsState clip=g.Save();g.SetClip(new Rectangle(21,49,598,232));SceneShot(m.Stage,scene,m.SceneFrame);g.Restore(clip);Box(20,48,600,234,Catalog.Stages[m.Stage].Accent);
            Panel(20,291,600,76,Pink);
            string speaker=String.IsNullOrEmpty(scene.Speaker)?"Narrador":scene.Speaker;
            T(speaker,33,300,Pink,1);T(scene.Title.Length>58?scene.Title.Substring(0,55)+"...":scene.Title,245,300,Gold,1);
            Wrap(scene.Text,33,318,573,Cream,1,13);
            T("ENTER: CONTINUAR / ESPACO: PULAR ESTAS CENAS",24,382,Cyan,1);
            T("CENA "+Math.Max(1,m.ScenePage)+" DE "+Math.Max(1,m.SceneCount),537,382,Muted,1);
        }
        private void SceneShot(int stage,SceneDefinition scene,int index)
        {
            string shot=(scene.Shot??"wide").ToLowerInvariant();
            string speaker=String.IsNullOrEmpty(scene.Speaker)?"Supla":scene.Speaker;
            bool wide=shot=="wide"||shot=="crowd";
            Tableau(stage,scene.Act,wide);
            if(shot=="wide")return;
            if(shot=="medium")
            {
                R(Color.FromArgb(74,Ink),21,49,598,232);
                Player(244,232,0,false,5);SceneProp(stage,454,218,1,index,scene.Text);
                return;
            }
            if(shot=="close")
            {
                R(Color.FromArgb(155,Ink),21,49,598,232);
                Portrait(speaker,217,239,4);SceneProp(stage,465,208,1,index,scene.Text);
                T(speaker,390,91,Catalog.Stages[stage].Accent,speaker.Length>18?1:2);return;
            }
            if(shot=="detail")
            {
                R(Color.FromArgb(167,Ink),21,49,598,232);SceneProp(stage,320,244,2,index,scene.Text);
                return;
            }
            if(shot=="duo")
            {
                R(Color.FromArgb(133,Ink),21,49,598,232);
                string other=speaker.IndexOf("Supla",StringComparison.OrdinalIgnoreCase)>=0||speaker.IndexOf("Papito",StringComparison.OrdinalIgnoreCase)>=0?"Nina":"Supla";
                Portrait(speaker,188,240,4);Portrait(other,458,240,4);
                R(Catalog.Stages[stage].Accent,311,118,2,100);T(speaker,97,74,Gold,1);T(other,423,74,Cyan,1);return;
            }
            if(shot=="boss")
            {
                R(Color.FromArgb(105,Ink),21,49,598,232);int boss=stage==4?1:stage==7?2:0;
                Player(190,237,0,true,4);GraphicsState pose=g.Save();g.TranslateTransform(447,228);g.ScaleTransform(2,2);Rival(0,0,boss,true,0,false);g.Restore(pose);
                T(Catalog.Bosses[boss].Name,333,78,Catalog.Bosses[boss].Color,2);
                R(Pink,303,112,3,120);T("VS",295,218,Gold,1);return;
            }
            if(shot=="band")
            {
                R(Color.FromArgb(39,Ink),21,49,598,232);
                Player(269,227,0,true,4);LargeFriend(153,225,Color.FromArgb(166,77,116));LargeFriend(424,223,Cyan);
                Drum(423,228);Amp(119,237,false);Amp(488,239,false);
                for(int n=0;n<3;n++){int x=177+n*132;T("*",x,104+(n%2)*17,n%2==0?Gold:Cyan,2);}
                return;
            }
            if(shot=="travel")
            {
                R(Color.FromArgb(75,Ink),21,49,598,232);
                int sway=reducedMotion?0:(int)(Math.Sin(animateTime*3)*2);
                GraphicsState van=g.Save();g.TranslateTransform(79,225+sway);g.ScaleTransform(2,2);Van(0,0);g.Restore(van);
                Player(495,228,0,false,3);
                T(Titles[Clamp(stage,0,8)],363,122,Cream,1);
                for(int n=0;n<4;n++)R(Color.FromArgb(108,113,117),65+n*61,258,32,2);return;
            }
            if(shot=="crowd")
            {
                R(Color.FromArgb(47,Ink),21,49,598,232);Player(321,218,0,true,4);
                for(int row=0;row<2;row++)for(int n=0;n<27;n++)
                {
                    int x=28+n*23+row*9,y=246+row*23;
                    int wave=reducedMotion?0:(int)(Math.Sin(animateTime*4+n)*2);
                    Color c=n%3==0?Color.FromArgb(125,67,107):n%3==1?Color.FromArgb(57,112,126):Color.FromArgb(112,101,130);
                    R(c,x,y+wave,9,9);R(c,x-4,y+7+wave,17,18);if(n%4==0){R(c,x-7,y-10+wave,3,20);R(c,x+13,y-8+wave,3,20);}
                }
                return;
            }
        }
        private void LargeFriend(int x,int y,Color shirt)
        {GraphicsState s=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(2,2);StageFriend(0,0,shirt);g.Restore(s);}
        private void Portrait(string name,int x,int y,int s)
        {
            string n=(name??"").ToLowerInvariant();bool papito=n.Contains("supla")||n.Contains("papito");bool nina=n.Contains("nina");bool bia=n.Contains("bia");bool duda=n.Contains("duda");bool chiado=n.Contains("chiado")||n.Contains("sergio");bool lista=n.Contains("lista")||n.Contains("cesar");bool maestro=n.Contains("maestro")||n.Contains("valter");
            Color skin=nina||duda?Color.FromArgb(196,139,111):Color.FromArgb(231,173,132);
            Color hair=papito?Gold:nina?Color.FromArgb(107,48,46):bia?Color.FromArgb(57,29,45):duda?Color.FromArgb(120,77,48):Color.FromArgb(60,41,40);
            Color shirt=papito?Ink:nina?Cyan:bia?Pink:duda?Color.FromArgb(129,99,158):lista?Color.FromArgb(131,66,160):maestro?Cream:Color.FromArgb(65,121,139);
            R(Color.FromArgb(36,Ink),x-23*s,y-4*s,46*s,14*s);
            R(hair,x-13*s,y-36*s,26*s,22*s);
            if(papito)
            {
                R(hair,x-14*s,y-39*s,4*s,11*s);R(hair,x-6*s,y-43*s,4*s,14*s);R(hair,x+3*s,y-41*s,4*s,12*s);R(hair,x+11*s,y-38*s,4*s,10*s);
            }
            else if(nina||bia||duda)
            {R(hair,x-15*s,y-29*s,6*s,31*s);R(hair,x+10*s,y-29*s,6*s,31*s);}
            R(skin,x-10*s,y-28*s,20*s,20*s);R(Color.FromArgb(160,102,82),x-11*s,y-20*s,2*s,6*s);R(Color.FromArgb(160,102,82),x+10*s,y-20*s,2*s,6*s);
            R(skin,x-4*s,y-8*s,8*s,9*s);R(shirt,x-20*s,y,40*s,12*s);R(shirt,x-14*s,y-3*s,28*s,5*s);
            if(papito||lista)
            {R(Ink,x-11*s,y-24*s,22*s,6*s);R(Color.FromArgb(81,94,107),x-7*s,y-23*s,4*s,s);R(Color.FromArgb(81,94,107),x+3*s,y-23*s,4*s,s);}
            else
            {R(Ink,x-6*s,y-22*s,3*s,2*s);R(Ink,x+4*s,y-22*s,3*s,2*s);R(hair,x-7*s,y-25*s,5*s,s);R(hair,x+3*s,y-25*s,5*s,s);}
            R(Color.FromArgb(173,109,91),x-2*s,y-18*s,4*s,3*s);R(Ink,x-5*s,y-11*s,11*s,2*s);R(Cream,x-3*s,y-11*s,7*s,s);
            if(papito){R(Cream,x-5*s,y-1*s,10*s,11*s);R(Pink,x-2*s,y+2*s,4*s,7*s);R(Muted,x-15*s,y,s,9*s);R(Muted,x+14*s,y,s,9*s);}
            if(chiado){R(hair,x-8*s,y-14*s,17*s,7*s);R(Ink,x-16*s,y-29*s,5*s,16*s);R(Ink,x+12*s,y-29*s,5*s,16*s);}
            if(maestro){R(Pink,x-s,y,3*s,10*s);}
        }
        private void SceneProp(int stage,int cx,int cy,int scale,int frame,string context)
        {
            GraphicsState s=g.Save();g.TranslateTransform(cx,cy);g.ScaleTransform(scale,scale);
            string detail=(context??"").ToLowerInvariant();
            bool paper=detail.Contains("nota")||detail.Contains("comprov")||detail.Contains("autoriza")||detail.Contains("credencia")||detail.Contains("patch")||detail.Contains("lista");
            if(paper)
            {
                R(Color.FromArgb(133,94,64),-69,-90,138,95);R(Cream,-62,-84,124,82);R(Muted,-18,-95,36,13);
                string heading=detail.Contains("patch")?"CANAIS DO PALCO":detail.Contains("nota")?"NOTA DO CONSERTO":"EQUIPE AUTORIZADA";
                T(heading,-heading.Length*3,-72,Ink,1);
                for(int row=0;row<4;row++){R(Color.FromArgb(108,117,118),-48,-51+row*12,76,2);T("+",41,-54+row*12,Color.FromArgb(43,121,96),1);}
                T("CONFERIDO",-24,8,Gold,1);g.Restore(s);return;
            }
            if(detail.Contains("tomad")||detail.Contains("consert")||detail.Contains("rodas")||detail.Contains("travas"))
            {
                R(Color.FromArgb(55,65,70),-80,-76,160,65);Box(-80,-76,160,65,Muted);
                for(int n=0;n<3;n++){int x=-57+n*45;R(Cream,x,-59,25,27);R(Ink,x+6,-53,3,7);R(Ink,x+15,-53,3,7);}
                Line(Gold,-64,-15,-39,-4);Line(Gold,-39,-4,12,-4);Line(Gold,12,-4,48,-14);R(Pink,44,-17,16,6);
                T("CONFIRA OS CONECTORES",-60,9,Gold,1);g.Restore(s);return;
            }
            if(stage==8&&detail.Contains("cartaz"))
            {
                for(int n=0;n<4;n++){int x=-82+n*43;R(n%2==0?Pink:Gold,x,-87,37,73);Box(x,-87,37,73,Cream);T(n%2==0?"PUNK":"ROCK",x+6,-74,Ink,1);R(Ink,x+8,-49,21,18);}
                T("CARTAZES DO SALAO",-48,8,Cream,1);g.Restore(s);return;
            }
            if(stage==2&&detail.Contains("fonte"))
            {
                R(Ink,-70,-84,80,78);Box(-70,-84,80,78,Muted);Box(-60,-64,60,50,Cyan);R(Gold,-59,-77,10,2);
                R(Color.FromArgb(54,64,69),33,-51,42,42);Box(33,-51,42,42,Gold);T("+",51,-36,Gold,1);Line(Gold,13,-24,32,-24);
                T("AMP E FONTE",-33,10,Cream,1);g.Restore(s);return;
            }
            if(stage==0)
            {
                R(Color.FromArgb(57,44,56),-63,-74,126,64);Box(-63,-74,126,64,Gold);R(Gold,-17,-86,34,12);R(Cream,-11,-56,22,30);
                T("KIT DA BANDA",-36,-5,Gold,1);T("MIC / GUITARRA / CABOS",-63,9,Cream,1);
            }
            else if(stage==1)
            {
                for(int n=0;n<3;n++)
                {int x=-69+n*49;R(n%2==0?Pink:Gold,x,-80,42,57);R(Ink,x+4,-74,34,34);Box(x+8,-70,26,26,Muted);R(n%2==0?Cyan:Pink,x+16,-62,10,10);T("LP",x+15,-36,Ink,1);}
                T("DISCOS E FANZINES",-48,-4,Cream,1);
            }
            else if(stage==2)
            {
                R(Color.FromArgb(45,63,67),-79,-87,158,79);Box(-79,-87,158,79,Muted);
                string[] words={"SOL","RAIO","LUA"};Color[] colors={Gold,Cyan,Pink};
                for(int n=0;n<3;n++){int x=-60+n*48;R(colors[n],x,-65,25,22);R(n==frame%3?Cream:Ink,x+6,-59,13,10);T(words[n],x+2,-31,Cream,1);}
                T("LIGUE NA ORDEM",-39,3,Gold,1);
            }
            else if(stage==3)
            {
                R(Color.FromArgb(60,70,77),-78,-84,156,75);Box(-78,-84,156,75,Muted);
                R(Ink,-69,-72,62,43);for(int n=0;n<7;n++)Line(Cyan,-64+n*7,-52+(n%2)*8,-57+n*7,-44-(n%2)*8);
                for(int n=0;n<3;n++){R(Gold,8+n*22,-69,12,28);R(Cream,10+n*22,-72,8,5);R(Color.FromArgb(79,56,49),8+n*22,-37,12,5);}
                T("SEM CHIADO",-27,4,Gold,1);
            }
            else if(stage==4)
            {
                R(Color.FromArgb(137,95,61),-55,-89,110,94);R(Cream,-48,-82,96,77);R(Muted,-16,-95,32,14);T("LISTA DA BANDA",-39,-70,Ink,1);
                string[] names={"SUPLA","NINA","BIA","DUDA"};for(int n=0;n<4;n++){T(names[n],-36,-51+n*12,Ink,1);T("+",29,-51+n*12,Color.FromArgb(44,118,94),1);}
            }
            else if(stage==5)
            {
                R(Cream,-69,-90,138,96);Box(-69,-90,138,96,Gold);T("ENSAIO / ROTEIRO",-45,-78,Ink,1);
                for(int n=0;n<4;n++){R(Muted,-54,-59+n*12,108,1);T((n+1)+".",-55,-57+n*12,Ink,1);R(Color.FromArgb(67,81,98),-35,-55+n*12,61,2);}
                T("TODO MUNDO JUNTO",-45,-3,Color.FromArgb(58,112,99),1);
            }
            else if(stage==6)
            {
                R(Color.FromArgb(64,62,73),-75,-67,65,62);Box(-75,-67,65,62,Cyan);R(Color.FromArgb(64,62,73),4,-91,73,86);Box(4,-91,73,86,Gold);
                T("AMP",-52,-43,Cyan,1);T("CABOS",23,-59,Gold,1);T("CARGA DO SHOW",-36,11,Cream,1);
            }
            else if(stage==7)
            {
                R(Color.FromArgb(45,53,67),-89,-92,178,93);Box(-89,-92,178,93,Muted);
                for(int n=0;n<8;n++){int x=-75+n*20;R(Cyan,x,-80,9,10);R(Ink,x+3,-60,2,44);R(n%2==0?Gold:Pink,x-1,-46+(n%3)*8,11,5);T((n+1).ToString(),x+2,-8,Cream,1);}
                T("O SOM DA BANDA",-39,12,Gold,1);
            }
            else
            {
                R(Color.FromArgb(92,42,102),-73,-88,146,93);Box(-73,-88,146,93,Gold);Box(-67,-82,134,81,Pink);
                T("CONVITE ROXO",-36,-69,Gold,1);T("MADAME SATA",-33,-47,Cream,1);
                for(int n=0;n<3;n++){R(Gold,-44+n*33,-25,17,12);T("+",-38+n*33,-22,Ink,1);}
            }
            g.Restore(s);
        }
        private void Tableau(int stage,int act,bool cast)
        {
            R(Color.FromArgb(25,32,49),21,49,598,232);
            // Layered silhouettes establish place; these narrative tableaux do
            // not simulate a map or claim to reproduce an actual historical gig.
            for(int i=0;i<19;i++)
            {
                int x=22+i*34;int h=27+(i*19)%50;R(Color.FromArgb(43,53,70),x,148-h,28,h);
                for(int xx=x+4;xx<x+25;xx+=7)R(Color.FromArgb(99,112,124),xx,152-h,3,4);
            }
            R(FloorColor(stage,""),21,148,598,133);
            if(stage==0)
            {
                R(Color.FromArgb(213,55,56),94,83,453,12);R(Color.FromArgb(213,55,56),101,91,14,103);R(Color.FromArgb(213,55,56),522,91,14,103);
                R(Color.FromArgb(61,109,123),127,98,383,51);for(int x=131;x<505;x+=18)R(Color.FromArgb(154,190,184),x,102,12,40);
                T("MASP",277,115,Cream,3);Van(100,232);Tree(572,217);
                R(Color.FromArgb(82,72,68),384,222,37,25);Box(384,222,37,25,Gold);R(Gold,397,216,12,6);
            }
            else if(stage==1)
            {
                R(Color.FromArgb(43,35,47),64,65,512,139);
                for(int floor=0;floor<3;floor++)
                {
                    int y=82+floor*40;R(Color.FromArgb(157,94,83),65,y,510,4);
                    for(int i=0;i<8;i++){R(Color.FromArgb(32,30,40),78+i*61,y+9,49,24);R(i%2==0?Gold:Pink,78+i*61,y+9,49,3);}
                }
                T("GALERIA DO ROCK",166,68,Gold,3);Line(Muted,550,94,486,192);Line(Muted,558,94,494,192);
                for(int i=0;i<8;i++)Line(Muted,548-i*8,100+i*12,557-i*8,100+i*12);
            }
            else if(stage==2)
            {
                R(Color.FromArgb(170,196,179),21,60,598,91);R(Color.FromArgb(53,111,108),40,70,560,17);T("M  REPUBLICA / LINHA VERMELHA",145,75,Cream,1);
                R(Color.FromArgb(110,138,140),44,100,551,67);R(Color.FromArgb(47,103,105),44,158,551,9);
                for(int i=0;i<9;i++){R(Color.FromArgb(32,61,77),54+i*61,110,40,28);R(Color.FromArgb(192,210,191),61+i*61,115,26,4);}
                R(Gold,25,177,591,4);for(int x=28;x<615;x+=19)R(Color.FromArgb(76,105,95),x,184,9,3);
            }
            else if(stage==3)
            {
                R(Color.FromArgb(68,82,85),57,68,529,103);
                for(int i=0;i<3;i++){int y=81+i*30;R(Color.FromArgb(153,119,70),66,y,510,4);for(int x=76;x<565;x+=39){R(Color.FromArgb(51,54,67),x,y-15,26,15);R(Cyan,x+4,y-11,6,4);}}
                T("SANTA IFIGENIA / CONSERTOS",149,69,Gold,2);
                R(Color.FromArgb(88,67,57),353,202,189,29);R(Gold,353,202,189,4);for(int i=0;i<4;i++)Amp(374+i*39,198,false);
                Rival(469,225,0,true,(int)(animateTime*3)%2,false);
            }
            else if(stage==4)
            {
                R(Color.FromArgb(66,52,46),58,62,524,135);
                for(int y=66;y<196;y+=12)for(int x=62+(y/12%2)*15;x<580;x+=30){R(Color.FromArgb(100,69,54),x,y,27,9);R(Color.FromArgb(127,84,60),x,y,27,1);}
                R(Color.FromArgb(103,108,111),66,65,507,5);R(Color.FromArgb(103,108,111),70,65,7,132);R(Color.FromArgb(103,108,111),563,65,7,132);
                for(int x=82;x<560;x+=34){Line(Muted,x,70,x+16,87);Line(Muted,x+16,87,x+32,70);}
                R(Ink,173,84,296,52);Box(173,84,296,52,Gold);T("HANGAR 110",202,96,Gold,4);
                R(Gold,86,115,47,52);T("PUNK",93,124,Ink,1);T("ROCK",93,139,Ink,1);R(Pink,145,142,34,49);T("DIY",152,152,Ink,1);
                R(Ink,381,145,104,84);R(Color.FromArgb(124,84,63),381,145,15,84);R(Color.FromArgb(124,84,63),470,145,15,84);
                T("LISTA?",486,170,Gold,2);Rival(436,239,1,true,0,false);
            }
            else if(stage==5)
            {
                R(Color.FromArgb(61,52,48),49,61,538,114);for(int x=57;x<582;x+=13)for(int y=68;y<166;y+=12)R(Color.FromArgb(81,68,59),x,y,9,8);
                T("GARAGEM 013 / BIXIGA",164,79,Gold,3);R(Color.FromArgb(79,41,46),164,155,311,111);Box(164,155,311,111,Gold);
                Drum(380,204);Amp(191,224,false);Amp(465,222,false);StageFriend(386,221,Pink);StageFriend(454,234,Cyan);
            }
            else if(stage==6)
            {
                R(Color.FromArgb(71,104,92),21,142,598,16);R(Color.FromArgb(165,160,132),21,158,598,123);
                for(int i=0;i<4;i++){Tree(61+i*168,173);}
                R(Color.FromArgb(89,96,108),353,102,228,5);R(Color.FromArgb(89,96,108),353,104,6,93);R(Color.FromArgb(89,96,108),575,104,6,93);
                for(int i=0;i<8;i++){Line(Muted,360+i*26,82,378+i*26,102);}
                Van(91,235);R(Color.FromArgb(55,60,72),415,215,39,34);Box(415,215,39,34,Gold);R(Color.FromArgb(55,60,72),459,208,39,41);Box(459,208,39,41,Cyan);
                T("ANHANGABAU / MONTAGEM",169,119,Cream,2);
            }
            else if(stage==7)
            {
                R(Color.FromArgb(37,27,50),38,60,566,164);R(Color.FromArgb(96,95,117),38,67,566,5);
                for(int x=42;x<600;x+=27){Line(Muted,x,73,x+19,86);Line(Muted,x+19,73,x,86);}
                R(Ink,160,93,323,62);Box(160,93,323,62,Pink);T("PAPITO",214,106,Gold,5);
                Drum(367,198);Amp(189,205,false);Amp(486,207,false);StageFriend(398,218,Pink);StageFriend(457,225,Cyan);
                if(act==3)Rival(512,247,2,true,0,false);
                for(int i=0;i<37;i++){int x=27+i*16,y=272+(int)(Math.Sin(animateTime*5+i)*2);R(Color.FromArgb(62,51,78),x,y,7,7);R(Color.FromArgb(62,51,78),x-3,y+5,13,9);}
            }
            else
            {
                R(Color.FromArgb(59,27,43),51,59,539,161);
                for(int i=0;i<5;i++){int x=72+i*104;R(Color.FromArgb(103,52,64),x,75,76,135);Box(x,75,76,135,Color.FromArgb(145,91,91));R(Color.FromArgb(29,24,37),x+10,88,56,85);R(Gold,x+20,101,3,29);R(Gold,x+51,101,3,29);}
                R(Ink,157,58,326,34);T("MADAME SATA",191,68,Gold,4);R(Color.FromArgb(36,23,36),252,142,145,110);
                for(int x=259;x<391;x+=11)R(Color.FromArgb(83,42,65),x,145,6,106);
                T("UMA NOITE SECRETA",229,115,Cream,2);
            }
            int sway=reducedMotion?0:(int)(Math.Sin(time*2)*1.5);
            if(cast){Player(stage==7?270:263,236+sway,0,true,3);if(stage!=5&&stage!=7)StageFriend(322,246,Cyan);}
            R(Color.FromArgb(26,Ink),21,49,598,232);
        }
        private void StageFriend(int x,int y,Color shirt)
        {
            R(Color.FromArgb(54,33,39),x-8,y-31,16,12);R(Color.FromArgb(218,160,127),x-6,y-23,12,13);
            R(shirt,x-9,y-10,18,23);R(Ink,x-7,y+13,5,13);R(Ink,x+3,y+13,5,13);R(Cream,x-9,y+25,8,3);R(Cream,x+3,y+25,9,3);
        }
        private void Van(int x,int y)
        {
            R(Color.FromArgb(53,93,114),x,y-47,112,43);R(Color.FromArgb(133,178,184),x+6,y-42,45,18);R(Color.FromArgb(133,178,184),x+64,y-42,34,18);
            R(Cream,x+7,y-19,94,3);R(Ink,x+10,y-9,18,16);R(Ink,x+83,y-9,18,16);R(Muted,x+15,y-5,8,8);R(Muted,x+88,y-5,8,8);T("ROCK",x+57,y-11,Gold,1);
        }
        private void Tree(int x,int y)
        {R(Color.FromArgb(88,64,46),x-2,y-17,5,25);R(Color.FromArgb(37,88,63),x-19,y-44,39,29);R(Color.FromArgb(57,116,74),x-14,y-53,29,28);R(Color.FromArgb(87,136,83),x-7,y-53,15,9);}
        private void Drum(int x,int y)
        {R(Color.FromArgb(159,52,73),x-12,y-6,24,20);Box(x-12,y-6,24,20,Cream);R(Cream,x-20,y-20,13,2);R(Cream,x+8,y-18,15,2);R(Muted,x-14,y-18,1,13);R(Muted,x+15,y-16,1,11);}
        private void Amp(int x,int y,bool damage)
        {R(Ink,x-11,y-17,22,30);Box(x-11,y-17,22,30,damage?Pink:Muted);Box(x-7,y-9,14,17,Muted);R(Gold,x-6,y-13,4,1);}
        private void Star(int x,int y,Color c)
        {R(c,x,y-4,1,9);R(c,x-1,y-2,3,6);R(c,x-4,y-1,9,2);R(c,x-3,y+1,7,1);R(c,x-2,y+2,1,2);R(c,x+2,y+2,1,2);}
        private void DrawObstacle(Obstacle o,GameModel m)
        {
            int x=(int)o.X,y=(int)o.Y,w=(int)o.W,h=(int)o.H;
            string kind=(o.Kind??"").ToLowerInvariant();
            if(kind=="wall"){Wall(o,m);return;}
            if(kind=="hazard"||kind=="cable"||kind=="short"||kind=="track"){Hazard(o,m);return;}
            R(Color.FromArgb(70,0,0,0),x+3,y+3,w,h);
            if(o.Kind=="amp"||o.Kind=="speaker")
            {
                R(Color.FromArgb(19,22,31),x,y,w,h);Box(x,y,w,h,Muted);
                for(int yy=y+5;yy<y+h-3;yy+=4)R(Color.FromArgb(60,64,77),x+4,yy,w-8,1);
                if(o.Kind=="amp")
                {
                    T("ROCK",x+12,y+3,Gold,1);
                    R(Color.FromArgb(54,55,71),x,y-7,w,4);R(m.ObjectiveHP>30?Cyan:Pink,x,y-7,w*Math.Max(0,m.ObjectiveHP)/100,4);
                }
                else
                {
                    Box(x+4,y+5,w-8,8,Color.FromArgb(83,74,99));Box(x+4,y+15,w-8,8,Color.FromArgb(83,74,99));
                    R(Pink,x+3,y+2,3,1);
                }
            }
            else if(o.Kind=="canteiro")
            {
                R(Color.FromArgb(133,132,113),x,y,w,h);R(Color.FromArgb(218,210,177),x,y,w,3);
                R(Color.FromArgb(48,85,60),x+3,y+4,w-6,h-7);
                for(int i=0;i<w-8;i+=6){R(Color.FromArgb(72,120,73),x+5+i,y+5+(i%3),4,h-10);R(Color.FromArgb(119,147,80),x+5+i,y+5+(i%3),2,2);}
            }
            else if(o.Kind=="banca")
            {
                R(Color.FromArgb(89,100,96),x,y,w,h);R(Color.FromArgb(39,63,64),x+3,y+7,w-6,h-10);
                for(int i=0;i<5;i++){R(i%2==0?Pink:Cream,x+5+i*7,y+11,5,9);R(Color.FromArgb(45,55,56),x+6+i*7,y+14,3,1);}
                R(Color.FromArgb(41,118,101),x-1,y,w+2,6);T("JORNAIS",x+2,y-9,Color.FromArgb(39,69,68),1);
            }
            else if(o.Kind=="banco")
            {
                R(Color.FromArgb(71,66,59),x+5,y+h-4,4,4);R(Color.FromArgb(71,66,59),x+w-9,y+h-4,4,4);
                for(int yy=y;yy<y+h-4;yy+=5){R(Color.FromArgb(132,91,63),x,yy,w,4);R(Color.FromArgb(168,124,83),x,yy,w,1);}
            }
            else if(o.Kind=="bar")
            {
                R(Color.FromArgb(84,43,70),x,y,w,h);R(Color.FromArgb(153,77,108),x,y,w,6);
                R(Color.FromArgb(47,26,48),x+3,y+8,w-6,h-11);
                for(int xx=x+5;xx<x+w-4;xx+=7){R(Cyan,xx,y+1,3,3);R(Gold,xx+1,y,1,1);}
                R(Pink,x,y+h-2,w,2);
            }
            else if(o.Kind=="mixer")
            {
                R(Color.FromArgb(21,25,38),x,y,w,h);Box(x,y,w,h,Muted);
                for(int xx=x+4;xx<x+w-3;xx+=6){R(Color.FromArgb(65,72,87),xx,y+4,2,h-8);R(xx%2==0?Cyan:Pink,xx-1,y+7+(xx%5),4,2);}
                R(Cyan,x+4,y+2,w-8,1);
            }
            else if(o.Kind=="pillar"||o.Kind=="predio")
            {
                if(m.Stage==2)
                {
                    R(Color.FromArgb(85,126,121),x,y,w,h);R(Color.FromArgb(140,174,155),x+3,y+3,w-10,h-6);R(Color.FromArgb(41,79,82),x+w-6,y,6,h);
                    for(int xx=x+4;xx<x+w-7;xx+=7)for(int yy=y+5;yy<y+h-3;yy+=8)R(Color.FromArgb(168,190,168),xx,yy,5,5);
                    R(Color.FromArgb(35,88,90),x,y+26,w-7,7);T("M",x+w/2-5,y+26,Cream,1);
                }
                else if(m.Stage==8)
                {
                    R(Color.FromArgb(91,71,83),x,y,w,h);R(Color.FromArgb(161,126,129),x,y,w,5);R(Color.FromArgb(51,36,53),x+w-7,y,7,h);
                    for(int xx=x+5;xx<x+w-8;xx+=9)R(Color.FromArgb(133,104,113),xx,y+8,3,h-16);
                    R(Gold,x+4,y+7,w-15,2);R(Gold,x+4,y+h-12,w-15,2);
                }
                else
                {
                    R(Color.FromArgb(110,99,99),x,y,w,h);R(Color.FromArgb(177,157,140),x,y,w,4);R(Color.FromArgb(63,59,72),x+w-7,y,7,h);
                    for(int yy=y+8;yy<y+h-5;yy+=17)R(Color.FromArgb(142,125,119),x+4,yy,w-15,2);
                    R(Color.FromArgb(188,128,82),x+3,y+28,w-13,11);R(Color.FromArgb(42,38,48),x+5,y+31,w-17,5);
                }
            }
            else if(o.Kind=="turnstile")
            {
                R(Color.FromArgb(102,133,127),x,y,w,h);Box(x,y,w,h,Color.FromArgb(48,79,80));
                for(int xx=x+4;xx<x+w-3;xx+=12){R(Color.FromArgb(190,203,183),xx,y+2,5,h-4);R(Cyan,xx,y+2,3,2);Line(Color.FromArgb(46,80,81),xx+3,y+6,xx+9,y+10);}
            }
            else if(o.Kind=="sofa")
            {
                R(Color.FromArgb(64,77,62),x,y,w,h);R(Color.FromArgb(92,105,77),x+3,y+3,w-6,h-7);
                R(Color.FromArgb(125,129,89),x+3,y+2,w-6,4);R(Color.FromArgb(44,58,49),x+2,y+5,5,h-7);R(Color.FromArgb(44,58,49),x+w-7,y+5,5,h-7);
                R(Color.FromArgb(55,70,52),x+w/2,y+7,1,h-11);
            }
            else if(o.Kind=="rack")
            {
                R(Color.FromArgb(34,37,43),x,y,w,h);Box(x,y,w,h,Muted);
                for(int yy=y+3;yy<y+h-3;yy+=6){R(Color.FromArgb(77,78,82),x+3,yy,w-6,4);R(Cyan,x+5,yy+1,2,1);R(Gold,x+w-8,yy+1,3,1);}
            }
            else if(o.Kind=="monitor"||o.Kind=="caixa")
            {
                R(Color.FromArgb(54,56,71),x,y,w,h);R(Color.FromArgb(77,80,93),x,y,w,4);
                R(Color.FromArgb(26,30,44),x+3,y+5,w-6,h-8);Box(x+6,y+8,w-12,h-14,Color.FromArgb(71,76,92));
                R(Cyan,x+3,y+h-3,3,1);
            }
            else if(o.Kind=="tower")
            {
                R(Color.FromArgb(22,23,36),x,y,w,h);Box(x,y,w,h,Color.FromArgb(130,133,151));
                for(int yy=y+3;yy<y+h-4;yy+=9){Line(Muted,x+3,yy,x+w-4,yy+7);Line(Muted,x+w-4,yy,x+3,yy+7);}
                R(Pink,x+4,y+4,w-8,4);
            }
            else if(kind=="crate")
            {
                R(Color.FromArgb(91,74,58),x,y,w,h);Box(x,y,w,h,Color.FromArgb(172,135,83));
                Line(Color.FromArgb(158,120,77),x+3,y+3,x+w-4,y+h-4);Line(Color.FromArgb(158,120,77),x+w-4,y+3,x+3,y+h-4);
            }
            else
            {
                R(Color.FromArgb(76,72,90),x,y,w,h);Box(x,y,w,h,Muted);
            }
        }
        private void Wall(Obstacle o,GameModel m)
        {
            int x=(int)o.X,y=(int)o.Y,w=(int)o.W,h=(int)o.H;
            R(Color.FromArgb(70,0,0,0),x+4,y+5,w,h);
            if(m.Stage==0)
            {
                R(Color.FromArgb(147,137,118),x,y,w,h);R(Color.FromArgb(215,202,169),x,y,w,4);
                for(int xx=x+8;xx<x+w-5;xx+=22)R(Color.FromArgb(112,112,103),xx,y+6,1,h-10);
                R(Color.FromArgb(187,56,56),x,y+h-5,w,5);
            }
            else if(m.Stage==2)
            {
                R(Color.FromArgb(111,154,135),x,y,w,h);
                for(int xx=x+3;xx<x+w-3;xx+=8)for(int yy=y+3;yy<y+h-3;yy+=8)R(Color.FromArgb(169,195,169),xx,yy,6,6);
                R(Color.FromArgb(52,111,103),x,y+h/2-3,w,7);R(Cream,x,y,Math.Max(0,w),2);
            }
            else if(m.Stage==4||m.Stage==8)
            {
                R(Color.FromArgb(60,27,60),x,y,w,h);for(int xx=x;xx<x+w;xx+=7)R(m.Stage==8?Color.FromArgb(105,43,62):Color.FromArgb(92,34,89),xx,y,4,h);
                R(m.Stage==8?Gold:Pink,x,y,w,2);R(Color.FromArgb(36,22,42),x,y+h-3,w,3);
            }
            else if(m.Stage==5)
            {
                R(Color.FromArgb(47,43,44),x,y,w,h);
                for(int xx=x+3;xx<x+w-4;xx+=10)for(int yy=y+3;yy<y+h-3;yy+=9)
                {R(Color.FromArgb(74,63,57),xx,yy,7,6);R(Color.FromArgb(100,79,63),xx,yy,5,1);}
                R(Color.FromArgb(148,101,65),x,y+h-3,w,3);
            }
            else if(m.Stage==7)
            {
                R(Color.FromArgb(29,31,44),x,y,w,h);Box(x,y,w,h,Muted);
                if(w>=h)for(int xx=x+3;xx<x+w-8;xx+=14){Line(Muted,xx,y+2,xx+10,y+h-3);Line(Muted,xx+10,y+2,xx,y+h-3);}
                else for(int yy=y+3;yy<y+h-8;yy+=14){Line(Muted,x+2,yy,x+w-3,yy+10);Line(Muted,x+w-3,yy,x+2,yy+10);}
            }
            else
            {
                Color c=m.Stage==1?Color.FromArgb(112,86,91):m.Stage==3?Color.FromArgb(81,96,95):Color.FromArgb(100,123,103);
                R(c,x,y,w,h);R(Color.FromArgb(176,171,151),x,y,w,3);
                for(int xx=x+5;xx<x+w-4;xx+=12)R(Color.FromArgb(42,50,56),xx,y+6,2,h-10);
            }
        }
        private void Hazard(Obstacle o,GameModel m)
        {
            float phase=(m.HazardClock+(o.X+o.Y)*.003f)%5;bool active=phase>3.8f;
            Color c=active?Pink:phase>3?Gold:Color.FromArgb(92,115,117);
            int x=(int)o.X,y=(int)o.Y,w=(int)o.W,h=(int)o.H;
            R(Color.FromArgb(active?64:25,c),x,y,w,h);Box(x,y,w,h,c);
            if(w>=h)
            {
                int yy=y+h/2;
                for(int xx=x+3;xx<x+w-5;xx+=9)
                {
                    if(active){int dy=((xx/9+(int)(animateTime*14))%2==0)?-h/3:h/3;Line(c,xx,yy,xx+4,yy+dy);Line(c,xx+4,yy+dy,xx+8,yy);}
                    else R(c,xx,yy,4,2);
                }
            }
            else
            {
                int xx=x+w/2;
                for(int yy=y+3;yy<y+h-5;yy+=9)
                {
                    if(active){int dx=((yy/9+(int)(animateTime*14))%2==0)?-w/3:w/3;Line(c,xx,yy,xx+dx,yy+4);Line(c,xx+dx,yy+4,xx,yy+8);}
                    else R(c,xx,yy,2,4);
                }
            }
            if(phase>3){T("!",x+w/2-2,y-13,c,1);}
        }
        private void DrawExit(GameModel m)
        {
            if(!Visible(m.ExitX-34,m.ExitY-40,68,80))return;int x=(int)m.ExitX,y=(int)m.ExitY;bool ready=m.ReadyToExit();Color c=ready?Cyan:Muted;
            if(m.Stage==0||m.Stage==6){Van(x-28,y+8);}
            else
            {R(Color.FromArgb(24,28,43),x-16,y-29,33,49);Box(x-16,y-29,33,49,c);R(c,x-12,y-25,25,3);R(Gold,x+8,y-2,2,2);}
            Label(ready?"F / PROXIMO CAPITULO":"SAIDA DO LOCAL",x,y+28,ready?Gold:Muted);
        }
        private static readonly Dictionary<char,string> Glyphs = new Dictionary<char,string>
        {
            {'A',"0E11111F111111"},{'B',"1E11111E11111E"},{'C',"0F10101010100F"},{'D',"1E11111111111E"},
            {'E',"1F10101E10101F"},{'F',"1F10101E101010"},{'G',"0F10101711110F"},{'H',"1111111F111111"},
            {'I',"0E04040404040E"},{'J',"0702020212120C"},{'K',"11121418141211"},{'L',"1010101010101F"},
            {'M',"111B1515111111"},{'N',"11191513111111"},{'O',"0E11111111110E"},{'P',"1E11111E101010"},
            {'Q',"0E11111115120D"},{'R',"1E11111E141211"},{'S',"0F10100E01011E"},{'T',"1F040404040404"},
            {'U',"1111111111110E"},{'V',"11111111110A04"},{'W',"11111115151B11"},{'X',"11110A040A1111"},
            {'Y',"11110A04040404"},{'Z',"1F01020408101F"},{'0',"0E11131519110E"},{'1',"040C040404040E"},
            {'2',"0E11010204081F"},{'3',"1E01010E01011E"},{'4',"02060A121F0202"},{'5',"1F101E0101110E"},
            {'6',"0610101E11110E"},{'7',"1F010204080808"},{'8',"0E11110E11110E"},{'9',"0E11110F01010C"},
            {' ',"00000000000000"},{'.',"00000000000C0C"},{',',"00000000000C08"},{':',"000C0C000C0C00"},
            {';',"000C0C000C0C08"},{'!',"04040404040004"},{'?',"0E110102040004"},{'-',"0000001F000000"},
            {'+',"0004041F040400"},{'/',"01010204081010"},{'\\',"10100804020101"},{'|',"04040404040404"},
            {'(',"02040808080402"},{')',"08040202020408"},{'[',"0E08080808080E"},{']',"0E02020202020E"},
            {'%',"191A0204080B13"},{'=',"00001F001F0000"},{'>',"10080402040810"},{'<',"01020408040201"},
            {'*',"000A041F040A00"},{'"',"0A0A0A00000000"},{'\'',"04040400000000"},{'_',"0000000000001F"},{'#',"0A0A1F0A1F0A0A"}
        };
        private static char Fold(char c)
        {
            c=Char.ToUpperInvariant(c);
            if(c=='—'||c=='–')return '-';if(c=='→')return '>';if(c=='…')return '.';if(c=='’')return '\'';
            if("ÁÀÃÂÄ".IndexOf(c)>=0)return 'A';if("ÉÈÊË".IndexOf(c)>=0)return 'E';if("ÍÌÎÏ".IndexOf(c)>=0)return 'I';
            if("ÓÒÕÔÖ".IndexOf(c)>=0)return 'O';if("ÚÙÛÜ".IndexOf(c)>=0)return 'U';if(c=='Ç')return 'C';return c;
        }
        private void T(string text,int x,int y,Color color,int scale)
        {
            if(String.IsNullOrEmpty(text))return;
            int start=x;
            foreach(char raw in text)
            {
                if(raw=='\n'){x=start;y+=9*scale;continue;}
                string rows; if(!Glyphs.TryGetValue(Fold(raw),out rows))rows=Glyphs['?'];
                for(int row=0;row<7;row++)
                {
                    int bits=Convert.ToInt32(rows.Substring(row*2,2),16);
                    for(int col=0;col<5;col++)if((bits&(1<<(4-col)))!=0)R(color,x+col*scale,y+row*scale,scale,scale);
                }
                x+=6*scale;
            }
        }
        private int Wrap(string text,int x,int y,int width,Color color,int scale,int lineHeight)
        {
            if(String.IsNullOrEmpty(text))return y;
            int chars=Math.Max(1,width/(6*scale));string line="";
            foreach(string word in text.Split(' '))
            {
                if(line.Length>0&&line.Length+word.Length+1>chars){T(line,x,y,color,scale);y+=lineHeight;line="";}
                line+=(line.Length>0?" ":"")+word;
            }
            if(line.Length>0){T(line,x,y,color,scale);y+=lineHeight;}return y;
        }
        private void Player(int x,int y,int frame,bool performing,int scale,bool carrying=false)
        {
            // Original 13x23 blond punk sprite, two-step walk and guitar pose.
            int s=scale;int step=frame==1?1:0;
            R(Color.FromArgb(80,0,0,0),x-7*s,y+6*s,15*s,3*s);
            R(Gold,x-5*s,y-15*s,10*s,5*s);R(Gold,x-6*s,y-17*s,2*s,5*s);R(Gold,x-2*s,y-19*s,2*s,6*s);R(Gold,x+2*s,y-18*s,2*s,5*s);R(Gold,x+5*s,y-16*s,2*s,4*s);
            R(Color.FromArgb(241,187,143),x-4*s,y-10*s,8*s,6*s);R(Ink,x-4*s,y-9*s,8*s,2*s);R(Cream,x+2*s,y-6*s,3*s,s);
            R(Ink,x-5*s,y-4*s,10*s,10*s);R(Muted,x-5*s,y-4*s,s,9*s);R(Muted,x+4*s,y-4*s,s,9*s);
            R(Cream,x-2*s,y-3*s,4*s,5*s);R(Pink,x-s,y-s,2*s,3*s);
            R(Color.FromArgb(241,187,143),x-7*s,y-s,2*s,5*s);R(Color.FromArgb(241,187,143),x+5*s,y-s,2*s,5*s);
            R(Color.FromArgb(42,48,68),x-4*s,y+6*s,3*s,(4+step)*s);R(Color.FromArgb(42,48,68),x+s,y+6*s,3*s,(5-step)*s);
            R(Cream,x-5*s,y+(10+step)*s,4*s,2*s);R(Cream,x+s,y+(11-step)*s,5*s,2*s);
            // Cherry-red guitar and pale fretboard.
            if(carrying)
            {
                R(Color.FromArgb(73,51,63),x-8*s,y-s,17*s,12*s);Box(x-8*s,y-s,17*s,12*s,Gold);R(Cream,x-2*s,y+2*s,5*s,6*s);
                R(Color.FromArgb(241,187,143),x-10*s,y+s,3*s,5*s);R(Color.FromArgb(241,187,143),x+8*s,y+s,3*s,5*s);
            }
            else {R(Pink,x+3*s,y+s,5*s,6*s);R(Pink,x+s,y+3*s,8*s,3*s);R(Gold,x+7*s,y-s,6*s,2*s);R(Cream,x+12*s,y-2*s,2*s,3*s);}
            if(performing){T("*",x-15*s,y-11*s,Cyan,s);T("*",x+12*s,y-14*s,Gold,s);}
        }
        public void Dispose(){foreach(SolidBrush b in brushes.Values)b.Dispose();brushes.Clear();}
    }
}

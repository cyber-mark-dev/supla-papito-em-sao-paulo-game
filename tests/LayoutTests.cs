using System;
using System.Collections.Generic;
using SuplaSP;
// Explore the space by invoking real movement, not a duplicate collision implementation.
public static class LayoutTests
{
    private const int Width=108,Height=44;
    private static int count;
    private static void Check(bool value,string message){if(!value)throw new Exception("FAIL "+message);count++;Console.WriteLine("PASS "+message);}
    private static bool Near(bool[,] visited,float x,float y,float radius)
    {
        for(int ix=0;ix<Width;ix++)for(int iy=0;iy<Height;iy++)
            if(visited[ix,iy]&&GameModel.Distance(25+ix*4,71+iy*4,x,y)<radius)return true;
        return false;
    }
    private static bool[,] Explore(GameModel model)
    {
        bool[,] visited=new bool[Width,Height];Queue<int> queue=new Queue<int>();
        int sx=(int)Math.Round((model.X-25)/4),sy=(int)Math.Round((model.Y-71)/4);
        visited[sx,sy]=true;queue.Enqueue(sx*Height+sy);
        int[] dx={1,-1,0,0},dy={0,0,1,-1};
        while(queue.Count>0)
        {
            int cell=queue.Dequeue(),ix=cell/Height,iy=cell%Height;
            for(int d=0;d<4;d++)
            {
                int nx=ix+dx[d],ny=iy+dy[d];
                if(nx<0||nx>=Width||ny<0||ny>=Height||visited[nx,ny])continue;
                model.X=25+ix*4;model.Y=71+iy*4;model.Enemies.Clear();model.Bullets.Clear();model.Sounds.Clear();
                model.Update(4f/95,new InputState{MoveX=dx[d],MoveY=dy[d]});
                if(Math.Abs(model.X-(25+nx*4))>.02||Math.Abs(model.Y-(71+ny*4))>.02)continue;
                visited[nx,ny]=true;queue.Enqueue(nx*Height+ny);
            }
        }
        return visited;
    }
    public static int Main()
    {
        try
        {
            HashSet<string> layouts=new HashSet<string>();
            for(int stage=0;stage<5;stage++)
            {
                SaveData save=new SaveData();save.Unlocked=5;GameModel m=new GameModel(save,10);m.StartStage(stage);m.Invulnerable=100000;
                bool[,] visited=Explore(m);bool items=true,npcs=true;int cells=0;
                foreach(bool v in visited)if(v)cells++;
                foreach(WorldItem item in m.Items)items=items&&Near(visited,item.X,item.Y,22);
                foreach(Npc npc in m.Npcs)npcs=npcs&&Near(visited,npc.X,npc.Y,23);
                Check(cells>2200,"stage "+(stage+1)+" has connected playable space ("+cells+" cells)");
                Check(items,"stage "+(stage+1)+" all equipment, secret and healing reachable by movement");
                Check(npcs,"stage "+(stage+1)+" all NPC interactions reachable by movement");
                Check(Near(visited,m.ExitX,m.ExitY,25),"stage "+(stage+1)+" transition area reachable");
                string signature="";foreach(Obstacle obstacle in m.Obstacles)signature+=obstacle.Kind+":"+obstacle.X+","+obstacle.Y+";";
                layouts.Add(signature);
                if(stage==1)
                {
                    bool clear=true;
                    for(float x=72;x<420;x+=4)
                    {
                        float y=158+(float)Math.Sin(x*.025f)*9;
                        clear=clear&&Near(visited,x,y,8);
                    }
                    Check(clear,"Augusta escort has a continuous navigable route through the venue");
                }
            }
            Check(layouts.Count==5,"five different physical obstacle layouts");
            SaveData hazardSave=new SaveData();hazardSave.Unlocked=5;
            GameModel hazard=new GameModel(hazardSave,5);hazard.StartStage(1);hazard.Enemies.Clear();
            hazard.X=165;hazard.Y=73;hazard.HazardClock=3;hazard.Invulnerable=0;float safeHP=hazard.HP;
            hazard.Update(.02f,new InputState());Check(hazard.HP==safeHP,"live club cable does not damage outside its visible area");
            hazard.Y=158;hazard.HazardClock=3;hazard.Invulnerable=0;hazard.Update(.02f,new InputState());
            Check(hazard.HP<safeHP,"live club cable damages inside its visible area");
            Console.WriteLine("LAYOUT TESTS: "+count+" passed (real movement flood fill)");return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

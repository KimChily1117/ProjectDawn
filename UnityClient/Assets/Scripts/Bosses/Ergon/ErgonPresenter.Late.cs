using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ErgonPresenter
        {
            static readonly Color Tide = new Color(.21f,.91f,1f);
            static readonly Color Dawn = new Color(1f,.76f,.37f);
            static readonly Color Dusk = new Color(.77f,.52f,1f);
            static readonly Color Night = new Color(.025f,.044f,.108f);
            static Texture2D bloom, disc, rim;
            static Color Alpha(Color c,float a) { c.a=Mathf.Clamp01(a); return c; }
            static void PrepareFieldArt()
            {
                if(bloom!=null) return;
                bloom=Radial(96,0,true);
                disc=Radial(128,0,false);
                rim=Radial(256,.979f,false);
            }
            static void Oval(Texture2D tex,Vector2 center,float w,float h,Color c)
            {
                if(c.a>0 && w>0 && h>0) TintTexture(tex,new Rect(center.x-w*.5f,center.y-h*.5f,w,h),c);
            }
            static void Gem(Vector2 center,float size,Color c)
            {
                var m=GUI.matrix;
                RotateLocal(45,center);
                Fill(new Rect(center.x-size/2,center.y-size/2,size,size),c);
                GUI.matrix=m;
            }
            static void BeamRect(Vector2 p,float angle,float length,float width,Color c)
            {
                var m=GUI.matrix;
                RotateLocal(angle,p);
                Fill(new Rect(p.x-length/2,p.y-width/2,length,width),c);
                GUI.matrix=m;
            }
            static Vector2 Unit(float a) => new Vector2(Mathf.Cos(a),Mathf.Sin(a));

            // 2026-12-12 p3: the Codex phase-3 drawing (ThirdLake / FinalFloor / FinalBody, procedural) removed -- the original map 100011752
            //  (DungeonMaps/ergon3) and the composed phase-3 clips are drawn by ErgonPresenter.P3.cs.

            // 2026-12-12 p2 giant: GiantBody (Codex draft) removed -- the giant is drawn by ErgonPresenter.P2Giant.cs

            void LateWarning(RaidSimulation sim,int i,int k,Vector2 at,float age)
            {
                PrepareFieldArt();
                float P(int n)=>sim.ErgonObjP(i,n);
                float hit=P(0)*.001f, delay=P(6)*.001f, dt=age-hit;
                if(age<delay) return;
                float angle=P(1), size=P(2), width=P(3), u=Mathf.Clamp01((age-delay)/Mathf.Max(.001f,hit-delay));
                var c=sim.ErgonGiantSun?Dawn:Dusk; // 2026-12-12 p3: no phase-3 field rows any more (ErgonPresenter.P3.cs)
                var normal=Unit(-angle*Mathf.Deg2Rad);
                // 2026-12-12 p2 giant: the Codex giant cases (Split / Claw / Thread / Fog / Falling) removed (ErgonPresenter.P2Giant.cs)
                if(k==ErgonField.Ray)
                {
                    BeamRect(at,-angle,size,width+19,Alpha(c,.13f+u*.21f));
                    BeamRect(at,-angle,size,dt<0?2:width+6,Alpha(Color.white,dt<0?.95f:1-dt*1.65f));
                    BeamRect(at,-angle,size,dt<0?width*u:5,Alpha(c,.52f));
                    Gem(at,14+12*u,c);
                    if(k==ErgonField.Ray)
                    {
                        for(int n=-4;n<=4;n++)
                            Gem(at+normal*(n*165+u*130),7,Color.white);
                    }
                }
                else if(k==ErgonField.Halo)
                {
                    Oval(rim,at,size*2,size*.58f,c);
                    Oval(rim,at,size*2-6,size*.58f-2,Alpha(Color.white,u));
                    if(dt>=0) Oval(rim,at,size*2+16,size*.58f+5,Alpha(Color.white,1-dt*3));
                }
                else
                {
                    float radius=size;
                    if(dt<0)
                    {
                        float f=u;
                        Oval(rim,at,radius*2,radius*.58f,Alpha(c,.93f));
                        Oval(disc,at,radius*2*f,radius*.58f*f,Alpha(c,.27f));
                        Oval(rim,at,radius*2*f,radius*.58f*f,Alpha(Color.white,.52f));
                        var tip=at-new Vector2(0,97*(1-u)+10);
                        Oval(bloom,tip,66,66,Alpha(c,.9f));
                        Gem(tip,12,Color.white);
                        Gem(tip,7,c);
                    }
                    else
                    {
                        float power=Mathf.Clamp01(1-dt*1.75f);
                        Oval(bloom,at,radius*2,radius*1.1f,Alpha(c,power));
                        Oval(rim,at,radius*2,radius*.58f,Alpha(Color.white,power));
                        for(int j=0;j<5;j++)
                        {
                            var p=at+new Vector2((j-2)*radius*.22f,-(1-power)*88);
                            BeamRect(p,90+(j-2)*9,95*power,5,Alpha(Color.white,power));
                        }
                    }
                }
            }

            // 2026-12-12 p3: LateHud (Codex EX text bar) removed -- the phase-3 HUD is ErgonPresenter.P3.cs (original PATTERN UI in stage B3)
        }
    }
}

using TheLastArk.Data;
using TheLastArk.Run;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastArk.UI
{
    public enum ArkVisual { DistantStars = 1, NearStars = 2, Constellation = 3, Symbol = 5 }

    /// <summary>Draws each star field as one mesh, along with separate route and node glyph graphics.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArkConstellationGraphic : UnityEngine.UI.MaskableGraphic
    {
        public ArkVisual visual;
        public ArkNodeKind symbol;
        public Sprite starSprite;
        public override Texture mainTexture => starSprite != null ? starSprite.texture : base.mainTexture;
        public string selectedId;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (visual == ArkVisual.DistantStars || visual == ArkVisual.NearStars)
            {
                DrawStarField(vh, r, visual == ArkVisual.NearStars);
            }
            else if (visual == ArkVisual.Constellation)
            {
                var config = ArkProgressionConfig.Load();
                var data = ArkProgression.Data;
                var route = new HashSet<string>();
                CollectRoute(config, selectedId, route);
                foreach (var node in config.nodes)
                {
                    if (node == null) continue;
                    if (node.prerequisites == null || node.prerequisites.Length == 0)
                        Connection(vh, r, ArkProgressionConfig.Origin, node, true, route.Contains(node.id));
                    else foreach (string id in node.prerequisites)
                    {
                        var parent = config.Find(id); if (parent == null) continue;
                        bool open = !parent.placeholder && data.Level(id) >= parent.MaxLevel;
                        Connection(vh, r, parent.position, node, open, route.Contains(node.id) && route.Contains(id));
                    }
                }
            }
            else DrawSymbol(vh,r.center,Mathf.Min(r.width,r.height)*.43f);
        }

        private void DrawStarField(VertexHelper vh, Rect rect, bool near)
        {
            // A fixed seed keeps the sky stable when the canvas changes resolution.
            var random = new System.Random(near ? 144 : 732);
            var uv = starSprite != null ? UnityEngine.Sprites.DataUtility.GetOuterUV(starSprite) : new Vector4(0, 0, 1, 1);
            int count = near ? 48 : 180;
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(rect.xMin, rect.xMax, (float)random.NextDouble());
                float y = Mathf.Lerp(rect.yMin, rect.yMax, (float)random.NextDouble());
                float size = near ? Mathf.Lerp(5f, 11f, (float)random.NextDouble())
                                  : Mathf.Lerp(1.5f, 4f, (float)random.NextDouble());
                if (near && i % 8 == 0) size *= 1.65f;
                Color tint = new Color(.83f, .92f, 1f, Mathf.Lerp(near ? .38f : .22f, near ? .85f : .52f, (float)random.NextDouble()));
                int start = vh.currentVertCount;
                vh.AddVert(new Vector2(x-size, y-size), tint, new Vector2(uv.x,uv.y));
                vh.AddVert(new Vector2(x-size, y+size), tint, new Vector2(uv.x,uv.w));
                vh.AddVert(new Vector2(x+size, y+size), tint, new Vector2(uv.z,uv.w));
                vh.AddVert(new Vector2(x+size, y-size), tint, new Vector2(uv.z,uv.y));
                vh.AddTriangle(start, start+1, start+2);
                vh.AddTriangle(start, start+2, start+3);
            }
        }

        private static void CollectRoute(ArkProgressionConfig config, string id, HashSet<string> route)
        {
            if (string.IsNullOrEmpty(id) || !route.Add(id)) return;
            var node = config.Find(id);
            if (node?.prerequisites != null) foreach (string parent in node.prerequisites) CollectRoute(config, parent, route);
        }

        private static void Connection(VertexHelper vh, Rect rect, Vector2 from, ArkNodeDefinition node, bool open, bool selected)
        {
            Vector2 a=rect.min+Vector2.Scale(rect.size,from), b=rect.min+Vector2.Scale(rect.size,node.position);
            Vector2 direction=(b-a).normalized;
            bool completed=!node.placeholder && ArkProgression.Data.Level(node.id)>=node.MaxLevel;
            Color tint=selected?new Color(.55f,.84f,1f,.8f):completed?new Color(.28f,.73f,1f,.6f):open?new Color(.85f,.92f,1f,.48f):new Color(.48f,.59f,.75f,.26f);
            Line(vh,a+direction*12,b-direction*(node.major?22:13),selected?1.7f:1.3f,tint);
            if (open && !completed) Diamond(vh,Vector2.Lerp(a,b,.55f),Vector2.one*1.7f,tint);
        }

        private void DrawSymbol(VertexHelper vh, Vector2 p, float s)
        {
            Color c=color; float w=Mathf.Max(1.6f,s*.08f);
            if(symbol==ArkNodeKind.LeaderHealth)
            {
                Vector2[] v={new Vector2(0,-.8f),new Vector2(-.85f,.1f),new Vector2(-.75f,.65f),new Vector2(-.35f,.8f),new Vector2(0,.45f),new Vector2(.35f,.8f),new Vector2(.75f,.65f),new Vector2(.85f,.1f),new Vector2(0,-.8f)};
                for(int i=1;i<v.Length;i++)Line(vh,p+v[i-1]*s,p+v[i]*s,w,c);
            }
            else if(symbol==ArkNodeKind.LeaderMental)
            {
                for(int i=0;i<32;i++){float t=i/32f*Mathf.PI*2, t2=(i+1)/32f*Mathf.PI*2;Line(vh,p+new Vector2(Mathf.Cos(t),Mathf.Sin(t)*.55f)*s,p+new Vector2(Mathf.Cos(t2),Mathf.Sin(t2)*.55f)*s,w,c);}Ring(vh,p,s*.25f,w,c);
            }
            else if(symbol==ArkNodeKind.LeaderArmor || symbol==ArkNodeKind.LeaderMagicResist)
            {
                Vector2[] v={new Vector2(0,1),new Vector2(.8f,.6f),new Vector2(.65f,-.4f),new Vector2(0,-1),new Vector2(-.65f,-.4f),new Vector2(-.8f,.6f),new Vector2(0,1)};
                for(int i=1;i<v.Length;i++)Line(vh,p+v[i-1]*s,p+v[i]*s,w,c);
                if(symbol==ArkNodeKind.LeaderMagicResist) Diamond(vh,p,new Vector2(.22f,.48f)*s,c);
            }
            else if(symbol==ArkNodeKind.StartingGold)
            {
                Ring(vh,p,s*.78f,w,c);Line(vh,p-Vector2.up*s*.45f,p+Vector2.up*s*.45f,w,c);
            }
            else if(symbol==ArkNodeKind.VictoryMemory)
            {
                Vector2 a=p+new Vector2(-.7f,-.5f)*s,b=p+new Vector2(0,.8f)*s,d=p+new Vector2(.8f,-.2f)*s;
                Line(vh,a,b,w,c);Line(vh,b,d,w,c);Diamond(vh,a,Vector2.one*s*.18f,c);Diamond(vh,b,Vector2.one*s*.18f,c);Diamond(vh,d,Vector2.one*s*.18f,c);
            }
            else if(symbol==ArkNodeKind.LeaderAttack)
            {
                Vector2 tip=p+new Vector2(.8f,.95f)*s, grip=p-new Vector2(.75f,.8f)*s;
                Line(vh,grip,tip,w,c);Line(vh,p+new Vector2(-.6f,.05f)*s,p+new Vector2(.15f,-.6f)*s,w,c);
                Line(vh,tip,p+new Vector2(.05f,.75f)*s,w,c);Line(vh,tip,p+new Vector2(.7f,.2f)*s,w,c);
            }
            else if(symbol==ArkNodeKind.LeaderSpellPower)
            {
                Line(vh,p-Vector2.up*s,p+Vector2.up*s*.3f,w,c);
                Diamond(vh,p+Vector2.up*s*.6f,new Vector2(.4f,.55f)*s,c);
                Line(vh,p+new Vector2(-.65f,.6f)*s,p+new Vector2(-.95f,.6f)*s,w,c);
                Line(vh,p+new Vector2(.65f,.6f)*s,p+new Vector2(.95f,.6f)*s,w,c);
            }
            else if(symbol==ArkNodeKind.Character)
            {
                Ring(vh,p+Vector2.up*s*.35f,s*.28f,w,c);
                Line(vh,p+new Vector2(-.65f,-.75f)*s,p+new Vector2(-.55f,-.25f)*s,w,c);
                Line(vh,p+new Vector2(-.55f,-.25f)*s,p+new Vector2(.55f,-.25f)*s,w,c);
                Line(vh,p+new Vector2(.55f,-.25f)*s,p+new Vector2(.65f,-.75f)*s,w,c);
                Line(vh,p+new Vector2(-.65f,-.75f)*s,p+new Vector2(.65f,-.75f)*s,w,c);
            }
            else if(symbol==ArkNodeKind.TrainCustomization)
            {
                Box(vh,p,new Vector2(s*.7f,s*.8f),w,c);Box(vh,p+Vector2.up*s*.25f,new Vector2(s*.42f,s*.25f),w,c);
                Ring(vh,p+new Vector2(-.4f,-.48f)*s,s*.10f,w,c);Ring(vh,p+new Vector2(.4f,-.48f)*s,s*.10f,w,c);
                Line(vh,p+new Vector2(-.6f,-.8f)*s,p+new Vector2(-.85f,-1f)*s,w,c);Line(vh,p+new Vector2(.6f,-.8f)*s,p+new Vector2(.85f,-1f)*s,w,c);
            }
            else if(symbol==ArkNodeKind.RelicSummon)
            {
                Vector2[] v={new Vector2(0,1),new Vector2(.7f,.3f),new Vector2(.5f,-.65f),new Vector2(0,-1),new Vector2(-.5f,-.65f),new Vector2(-.7f,.3f),new Vector2(0,1)};
                for(int i=1;i<v.Length;i++)Line(vh,p+v[i-1]*s,p+v[i]*s,w,c);
                Line(vh,p+Vector2.up*s,p-Vector2.up*s,w*.7f,c);Line(vh,p+new Vector2(-.7f,.3f)*s,p+new Vector2(.7f,.3f)*s,w*.7f,c);
            }
            else
            {
                Box(vh,p,Vector2.one*s*.72f,w,c);
                Diamond(vh,p,Vector2.one*s*.09f,c);
                Diamond(vh,p+Vector2.one*s*.35f,Vector2.one*s*.09f,c);Diamond(vh,p-Vector2.one*s*.35f,Vector2.one*s*.09f,c);
                if(symbol==ArkNodeKind.Reroll){Line(vh,p+new Vector2(-1,.8f)*s,p+new Vector2(.3f,1.1f)*s,w,c);Line(vh,p+new Vector2(.3f,1.1f)*s,p+new Vector2(0,1.3f)*s,w,c);}
                else {var q=p+new Vector2(.85f,.85f)*s;Line(vh,q-Vector2.right*s*.3f,q+Vector2.right*s*.3f,w,c);Line(vh,q-Vector2.up*s*.3f,q+Vector2.up*s*.3f,w,c);}
            }
        }

        private static void Box(VertexHelper vh,Vector2 p,Vector2 s,float w,Color c){Line(vh,p+new Vector2(-s.x,-s.y),p+new Vector2(s.x,-s.y),w,c);Line(vh,p+new Vector2(s.x,-s.y),p+s,w,c);Line(vh,p+s,p+new Vector2(-s.x,s.y),w,c);Line(vh,p+new Vector2(-s.x,s.y),p-s,w,c);}
        private static void Ring(VertexHelper vh,Vector2 p,float r,float width,Color c){for(int i=0;i<64;i++){float a=i/64f*Mathf.PI*2,b=(i+1)/64f*Mathf.PI*2;Line(vh,p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,p+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,width,c);}}
        private static void Diamond(VertexHelper vh,Vector2 p,Vector2 s,Color c)=>Quad(vh,p+new Vector2(0,s.y),p+new Vector2(s.x,0),p-new Vector2(0,s.y),p-new Vector2(s.x,0),c,c,c,c);
        private static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color c){Vector2 d=(b-a).normalized;Vector2 n=new Vector2(-d.y,d.x)*width*.5f;Quad(vh,a+n,b+n,b-n,a-n,c,c,c,c);}
        private static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb,Color cc,Color cd){int n=vh.currentVertCount;vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,cb,Vector2.zero);vh.AddVert(c,cc,Vector2.zero);vh.AddVert(d,cd,Vector2.zero);vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);}
    }
}

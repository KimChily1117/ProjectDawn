using System.IO;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // Matches ErgonTimeField.shader. Extra batches share the same named grab.
        const int FieldBatch = 32;
        Material ergonFieldMaterial;
        bool ergonFieldTried;
        readonly Vector4[] fieldZones = new Vector4[FieldBatch], fieldAxes = new Vector4[FieldBatch];

        void PrepareErgonFields()
        {
            if (ergonFieldTried) return;
            ergonFieldTried = true;
            const string path = "Assets/Effects/ErgonTimeField.shader";
            Shader shader = null;
#if UNITY_EDITOR
            shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(path);
#else
            string file = Path.Combine(Application.streamingAssetsPath, "ergon-fields.bundle");
            var bundle = File.Exists(file) ? AssetBundle.LoadFromFile(file) : null;
            if (bundle != null)
            {
                shader = bundle.LoadAsset<Shader>(path);
                bundle.Unload(false);
            }
#endif
            if (shader != null && shader.isSupported)
                ergonFieldMaterial = new Material(shader);
            else
                Debug.LogWarning("[ERGON] Time field shader unavailable. Keeping the original layers.");
        }

        void RenderErgonFields()
        {
            if (Event.current.type != EventType.Repaint || ViewedRoom != sim.BossRoomId) return;
            PrepareErgonFields();
            if (ergonFieldMaterial == null) return;
            if (!sim.ErgonPhase3)
            {
                if (sim.ErgonPhase2 || sim.ErgonAction != ErgonRules.ActIncoming) return;
                float t = (sim.ErgonActionSeconds + PresentationExtrapolation()) * 1000f;
                float intro = Mathf.Clamp01((t-7340f)/260f) * (1f-Mathf.Clamp01((t-8780f)/400f));
                if (intro > 0f) BlitErgonFields(0, intro);
                return;
            }
            if (sim.ErgonObj == null || sim.ErgonP3Ex6CutIn) return;
            int count = 0;
            for (int i=0; i<ErgonObjRules.Cap; ++i)
            {
                int k = sim.ErgonObjKind(i);
                if (k!=ErgonP3Obj.TbCircle && k!=ErgonP3Obj.TbLine && k!=ErgonP3Obj.Ex0Ring &&
                    k!=ErgonP3Obj.X6TbRing && k!=ErgonP3Obj.Ex0Bomb) continue;
                if (sim.ErgonObjField(i,ErgonObjRules.Cur)!=1) continue;
                float size = sim.ErgonObjP(i,1);
                if (size<=0) continue;
                var zone = new Vector4(sim.ErgonObjX(i),sim.ErgonObjY(i),size,0);
                if (k==ErgonP3Obj.TbLine)
                {
                    float a = sim.ErgonObjP(i,2)*Mathf.Deg2Rad;
                    fieldAxes[count] = new Vector4(Mathf.Cos(a),-Mathf.Sin(a),0,0);
                    zone.w = -2000f; // negative encodes strip half-length
                }
                else if (k==ErgonP3Obj.Ex0Ring || k==ErgonP3Obj.X6TbRing)
                {
                    zone.z = size*1.5f;
                    zone.w = size;
                }
                fieldZones[count++] = zone;
                if (count==FieldBatch)
                {
                    BlitErgonFields(count,0f);
                    count=0;
                }
            }
            if (count>0) BlitErgonFields(count,0f);
        }

        void BlitErgonFields(int count, float intro)
        {
            var view = GUI.matrix;
            var inv = view.inverse;
            var origin = ScreenAt(RaidSimulation.ErgonAt(0,0),0);
            var m = ergonFieldMaterial;
            // Undo pan, zoom, shake, viewport scale and vertical map fit.
            m.SetVector("_MapX",new Vector4(inv.m00*Screen.width, inv.m01*Screen.height, inv.m03-origin.x, 0));
            m.SetVector("_MapY",new Vector4(inv.m10*Screen.width, inv.m11*Screen.height, inv.m13-origin.y, 0)/MapFitY);
            m.SetFloat("_Intro",intro);
            m.SetInt("_Count",count);
            if (count>0)
            {
                m.SetVectorArray("_Zones",fieldZones);
                m.SetVectorArray("_Axes",fieldAxes);
            }
            try
            {
                GUI.matrix=Matrix4x4.identity;
                Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,m);
            }
            finally { GUI.matrix=view; }
        }
    }
}

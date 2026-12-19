using System;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "빛의 마을을 원본대로 만들자.", then "입장은 배너 하나 만들지뭐."): 아름골 / 빛의 마을, the departure town of 깨어난 숲 (극).
    //  Geometry, doors, arrivals: VillageOfLightTown.cs (shared with the server). Pictures: Resources/VillageOfLight from
    //  Tools/ComposeTownMap.py villageoflight (original map layers + .twn cutscene + NPC field animations). Music: Tools/ImportVillageOfLightBgm.py.
    //  View layer like Hendon Myre (RaidDemoApp.NabelTown.cs SyncHendonBackdrop): one SpriteRenderer panorama per area in the DawnTown scene
    //  under the people, the area's original [NPC]s as OriginalAniSprite children of it. No IMGUI.
    //  Way in: the warp portal banner "깨어난 숲" (content 13, RaidDemoApp.WarpPortal.cs) -> Wait1; the left door of Wait1 -> the 극 waiting area,
    //  where the raid window (RaidDemoApp.RaidModeSelect.cs) opens for content 4.
    //  Not built (미확인 / later): NPC names and menus (로즐리 [create semi raid] / 아샤 [start semi raid] popups), the NPCs' [left] facing
    //  (drawn as the .ani is authored), ALS layers of the NPC animations, ambient sound tags, the phase maps Ex_Wait_1/2/3Phase.
    public sealed partial class RaidDemoApp
    {
        bool flowVillage; // the local player stands in 아름골 (VillageOfLightTown.IsVillage)
        GameObject[] villageBackdrop;
        VillageManifest villageManifest;
        bool villageManifestTried;
        Texture2D villageArrival;
        bool villageArrivalTried;
        readonly AudioClip[] villageMusic = new AudioClip[VillageOfLightTown.AreaCount];

        // .map [sound] tags of the two areas (VillageOfLightTown.Music) -> audio.xml FILE stems (Research/audio-dat-20261112/audio.xml 203064-5)
        static readonly string[] VillageMusicStems = { "ergon_town", "ergon_town_ex" };

        // The raid departure spot: the 극 waiting area (server MatchManager checks the same rule)
        bool FlowVillageDeparture => flowVillage && flowMe?.PosInfo != null
            && VillageOfLightTown.ErgonDepartureAt(flowMe.PosInfo.PosX, flowMe.PosInfo.PosY);

        [Serializable]
        sealed class VillageManifest
        {
            public VillageArea[] areas;
            public VillageNpcSheet[] npcSheets;
        }

        [Serializable]
        sealed class VillageArea
        {
            public int index;
            public VillageNpc[] npcs;
        }

        [Serializable]
        sealed class VillageNpc
        {
            public int id, x, y;
            public string facing;
        }

        [Serializable]
        sealed class VillageNpcSheet
        {
            public int id, loop;
            public string file, ani;
            public VillageCell[] cells;
            public VillageFrame[] frames;
        }

        [Serializable]
        sealed class VillageCell
        {
            public int x, y, w, h, ox, oy;
        }

        [Serializable]
        sealed class VillageFrame
        {
            public int cell, posX, posY, delay, alpha;
            public float rateX, rateY;
        }

        void SyncVillageBackdrop()
        {
            bool show = AtTown && flowPublic && flowVillage && flowMe?.PosInfo != null && flowCamera != null;
            int area = show ? VillageOfLightTown.AreaOf(flowMe.PosInfo.PosX) : -1;

            if (show && villageBackdrop == null)
            {
                villageBackdrop = new GameObject[VillageOfLightTown.AreaCount];
            }

            if (villageBackdrop == null)
            {
                return;
            }

            if (area >= 0 && villageBackdrop[area] == null)
            {
                var sprite = Resources.Load<UnityEngine.Sprite>(VillageOfLightTown.Panorama[area]);

                if (sprite != null)
                {
                    var go = new GameObject("VillageOfLight_" + area);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, flowCamera.gameObject.scene);
                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    renderer.sortingOrder = -1000;
                    go.transform.position = new Vector3(
                        VillageOfLightTown.X(area, 0),
                        VillageOfLightTown.Y(VillageOfLightTown.PanoramaTop[area]),
                        5f);
                    go.transform.localScale = Vector3.one * (VillageOfLightTown.Pixel * sprite.pixelsPerUnit); // sprite pivot: top left
                    villageBackdrop[area] = go;
                    BuildVillageNpcs(area, go, sprite.pixelsPerUnit);
                }
                else
                {
                    Debug.LogWarning("[VILLAGE] missing panorama " + VillageOfLightTown.Panorama[area]);
                }
            }

            for (int i = 0; i < villageBackdrop.Length; i++)
            {
                if (villageBackdrop[i] != null)
                {
                    villageBackdrop[i].SetActive(i == area);
                }
            }

            if (area == 0) // 2026-12-12 the original Seria gate of ForestOfAwakening_Wait1.map (RaidDemoApp.SeriaGate.cs)
            {
                SyncSeriaGate(villageSeriaGate, "VillageOfLight", villageBackdrop[0], VillageOfLightTown.PanoramaTop[0],
                    VillageOfLightTown.MapX(0, flowMe.PosInfo.PosX), VillageOfLightTown.MapY(flowMe.PosInfo.PosY));
            }

            if (area >= 0)
            {
                SyncVillageMusic(area);
            }
        }

        // The area's original [NPC] placements, each an OriginalAniSprite (Seria room pattern) under the panorama: local units = map px / ppu.
        //  A frame is drawn with its top-left at NPC point + [IMAGE POS] + the IMG frame offset (villageoflight.json npcSheetNote).
        void BuildVillageNpcs(int area, GameObject panorama, float ppu)
        {
            if (!villageManifestTried)
            {
                villageManifestTried = true;
                var text = Resources.Load<TextAsset>("VillageOfLight/villageoflight");
                villageManifest = text != null ? JsonUtility.FromJson<VillageManifest>(text.text) : null;
            }

            if (villageManifest?.areas == null || villageManifest.npcSheets == null)
            {
                Debug.LogWarning("[VILLAGE] missing VillageOfLight/villageoflight manifest");
                return;
            }

            int original = VillageOfLightTown.OriginalArea[area];

            foreach (var a in villageManifest.areas)
            {
                if (a.index != original || a.npcs == null)
                {
                    continue;
                }

                foreach (var npc in a.npcs)
                {
                    var sheet = Array.Find(villageManifest.npcSheets, s => s.id == npc.id);
                    var texture = sheet != null ? DnfRaidDemo.RaidDemoApp.LoadContentTexture("VillageOfLight/" + System.IO.Path.GetFileNameWithoutExtension(sheet.file)) : null;

                    if (texture == null || sheet.frames == null || sheet.cells == null)
                    {
                        Debug.LogWarning("[VILLAGE] missing NPC sheet " + npc.id);
                        continue;
                    }

                    var go = new GameObject("npc " + npc.id + " (" + sheet.ani + ")");
                    go.transform.SetParent(panorama.transform, false);
                    go.transform.localPosition = new Vector3(npc.x / ppu, -(npc.y - VillageOfLightTown.PanoramaTop[area]) / ppu, -.01f);
                    var child = new GameObject("Sprite");
                    child.transform.SetParent(go.transform, false);
                    var target = child.AddComponent<SpriteRenderer>();
                    target.sortingOrder = -999; // default sprite material: the sheets are straight alpha (ComposeTownMap.py), unlike the training gate

                    var view = go.AddComponent<OriginalAniSprite>();
                    int n = sheet.frames.Length;
                    view.SourceAni = sheet.ani;
                    view.Loop = sheet.loop != 0;
                    view.Frames = new UnityEngine.Sprite[n];
                    view.Offsets = new Vector2[n];
                    view.Delays = new int[n];
                    view.Alphas = new float[n];
                    view.Interpolate = new bool[n];
                    view.Rates = new Vector2[n];

                    for (int i = 0; i < n; i++)
                    {
                        var f = sheet.frames[i];
                        var c = sheet.cells[Mathf.Clamp(f.cell, 0, sheet.cells.Length - 1)];
                        var rect = new Rect(c.x, texture.height - c.y - c.h, c.w, c.h);
                        view.Frames[i] = UnityEngine.Sprite.Create(texture, rect, new Vector2(0, 1), ppu, 0, SpriteMeshType.FullRect);
                        view.Offsets[i] = new Vector2(f.posX + c.ox, f.posY + c.oy);
                        view.Delays[i] = f.delay;
                        view.Alphas[i] = f.alpha / 255f;
                        view.Rates[i] = new Vector2(f.rateX == 0 ? 1 : f.rateX, f.rateY == 0 ? 1 : f.rateY);
                    }

                    view.Target = target;
                }
            }
        }

        void SyncVillageMusic(int area)
        {
            if (villageMusic[area] == null)
            {
                villageMusic[area] = Resources.Load<AudioClip>("Sound/bgm_" + VillageMusicStems[area]);
            }

            var clip = villageMusic[area];

            if (clip != null && flowMusic != null && (flowMusic.clip != clip || !flowMusic.isPlaying))
            {
                flowMusic.Stop();
                flowMusic.clip = clip;
                flowMusic.Play();
            }
        }

        // The town's own arrival picture: Town/ForestOfAwakening.twn [cutscene images] Map/CutScene/VillageOfLight.img #0
        Texture2D VillageArrivalPicture()
        {
            if (!villageArrivalTried)
            {
                villageArrivalTried = true;
                villageArrival = DnfRaidDemo.RaidDemoApp.LoadContentTexture("VillageOfLight/arrival");
            }

            return villageArrival;
        }
    }
}

using ProjectDawn.View;
using System;
using System.Collections;
using Google.Protobuf.Protocol;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        bool flowNabelDistrict;
        bool flowHendon; // 2026-12-08 the local player stands in Hendon Myre (HendonTown.cs)
        GameObject[] hendonBackdrop;

        // Hendon Myre panoramas (Resources/HendonMyre, Tools/ComposeTownMap.py: original map layers, first animation frames) as sprites of the
        //  DawnTown scene, drawn by the town camera under the people; only the local player's area is shown.
        void SyncHendonBackdrop()
        {
            bool show = AtTown && flowPublic && flowHendon && flowMe?.PosInfo != null && flowCamera != null;
            int area = show ? HendonTown.AreaOf(flowMe.PosInfo.PosX) : -1;

            if (show && hendonBackdrop == null)
            {
                hendonBackdrop = new GameObject[HendonTown.AreaCount];
            }

            if (hendonBackdrop == null)
            {
                return;
            }

            if (area >= 0 && hendonBackdrop[area] == null)
            {
                var sprite = Resources.Load<Sprite>(HendonTown.Panorama[area]);

                if (sprite != null)
                {
                    var go = new GameObject("HendonMyre_" + area);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, flowCamera.gameObject.scene);
                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    renderer.sortingOrder = -1000;
                    go.transform.position = new Vector3(HendonTown.X(area, 0), HendonTown.Y(HendonTown.PanoramaTop[area]), 5f);
                    go.transform.localScale = Vector3.one * (HendonTown.Pixel * sprite.pixelsPerUnit); // sprite pivot: top left
                    hendonBackdrop[area] = go;
                }
                else
                {
                    Debug.LogWarning("[HENDON] missing panorama " + HendonTown.Panorama[area]);
                }
            }

            for (int i = 0; i < hendonBackdrop.Length; i++)
            {
                if (hendonBackdrop[i] != null)
                {
                    hendonBackdrop[i].SetActive(i == area);
                }
            }

            SyncTrainingGate(hendonBackdrop[0]); // 2026-12-08 the original door marker of the 수련의 방 (RaidDemoApp.TrainingRoom.cs)

            if (area == 0) // 2026-12-12 the original Seria gate of new_hendon_main.map (RaidDemoApp.SeriaGate.cs)
            {
                SyncSeriaGate(hendonSeriaGate, "HendonMyre", hendonBackdrop[0], HendonTown.PanoramaTop[0],
                    HendonTown.MapX(0, flowMe.PosInfo.PosX), HendonTown.MapY(flowMe.PosInfo.PosY));
            }
        }
        Texture2D nabelTownArt;
        bool nabelTownArtTried;
        int FlowTownContentId => flowTrainingPending
            ? ProjectDawn.Combat.RaidCatalog.Training // 2026-12-08 수련의 방 asked from Hendon Myre (RaidDemoApp.TrainingRoom.cs)
            : flowNabelDistrict ? ProjectDawn.Combat.RaidCatalog.Nabel
            : flowVillage ? ProjectDawn.Combat.RaidCatalog.Ergon : ProjectDawn.Combat.RaidCatalog.Bakal;
        // 2026-12-11 깨어난 숲 (극) departs from the 극 waiting area of 아름골 (RaidDemoApp.VillageOfLight.cs, reached by the warp portal banner
        //  "깨어난 숲"); the former launch switch --raid ergon / --raid-content 4 is gone.
        bool FlowWantsNabel => Arg("--raid", "").Equals("nabel", StringComparison.OrdinalIgnoreCase) || Arg("--raid-content", "") == "2";

        // Movement remains in the shared public-town room. Only a server-confirmed
        // crossing switches the camera/art/match content; no client teleport is sent.
        void ConfirmTownDistrict(S_Move movement)
        {
            if (!AtTown || flowBusy || !flowPublic || flowMe == null || movement.PlayerId != flowMe.ObjectId || movement.PosInfo == null)
            {
                return;
            }

            bool next = TownTravelRules.IsNabelDeparture(movement.PosInfo.PosX, movement.PosInfo.PosY);

            if (next != flowNabelDistrict)
            {
                StartCoroutine(FadeTownDistrict(next));
            }
        }

        IEnumerator FadeTownDistrict(bool nabel)
        {
            flowBusy = true;
            inventoryWindow = skillWindow = false;
            float t = 0;

            while (t < .18f)
            {
                t += Time.unscaledDeltaTime;
                flowFade = Mathf.Clamp01(t / .18f);
                yield return null;
            }

            flowNabelDistrict = nabel;

            if (nabel && string.IsNullOrEmpty(Arg("--party-size", "")))
            {
                flowPartySize = 12;
                flowBattleSize = 4;
            }

            FlowTownCamera();
            flowStatus = nabel ? "태초의 경계 · 4명씩 최대 3파티로 인공신 나벨 작전에 출발합니다." : "기계혁명 전초기지 · 다른 출발지는 세리아방에서 선택하세요.";
            FlowRecord("TownDistrictConfirmed " + (nabel ? "Nabel" : "Bakal"));
            t = 0;

            while (t < .22f)
            {
                t += Time.unscaledDeltaTime;
                flowFade = 1 - Mathf.Clamp01(t / .22f);
                yield return null;
            }

            flowFade = 0;
            flowBusy = false;
            Capture(nabel ? "town-nabel-boundary.png" : "town-bakal-outpost.png");
        }
        bool townDestinationOpen;

        void SelectTownDestination(int content, bool publicArea = true)
        {
            if (!AtTown || flowBusy || flowAppearancePending || flowMe == null || pauseMenu)
            {
                return;
            }

            if (!TownTravelRules.CanSelectDestination(flowPublic, publicArea, content, flowMe.PosInfo.PosX, flowMe.PosInfo.PosY))
            {
                return;
            }

            townDestinationOpen = false;
            inventoryWindow = skillWindow = false;

            if (publicArea && content == 2 && string.IsNullOrEmpty(Arg("--party-size", "")))
            {
                flowPartySize = 12;
                flowBattleSize = 4;
            }

            StartCoroutine(FlowGateFade(publicArea, content));
        }

        // 2026-12-05: the IMGUI chooser (DrawTownDestinationChooser) is replaced by the uGUI warp portal window, RaidDemoApp.WarpPortal.cs
        void DrawTownDistrictSignposts()
        {
        }

        Vector2 TownDistrictScreen(float x, float y)
        {
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * scale) * .5f, oy = (Screen.height - 800 * scale) * .5f;
            var point = flowCamera.WorldToScreenPoint(new Vector3(x, y, 0));
            return new Vector2((point.x - ox) / scale, (Screen.height - point.y - oy) / scale);
        }

        void DrawNabelTownBackdrop()
        {
            if (!flowNabelDistrict || !flowPublic)
            {
                return;
            }

            if (!nabelTownArtTried)
            {
                nabelTownArtTried = true;
                var bytes = Resources.Load<TextAsset>("NabelExpansion/town_gate");

                if (bytes != null)
                {
                    nabelTownArt = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    DnfRaidDemo.RaidDemoApp.LoadContentPng(ref nabelTownArt, bytes.bytes);
                    nabelTownArt.wrapMode = TextureWrapMode.Clamp;
                }
                else
                {
                    nabelTownArt = DnfRaidDemo.RaidDemoApp.LoadContentTexture("NabelExpansion/town_gate");
                }
            }

            if (nabelTownArt != null)
            {
                WorldDraw.DrawTexture(
                    new Rect(640 - Mathf.Max(640f, ViewHalfW), 0, Mathf.Max(1280f, WindowViewW), 730),
                    nabelTownArt,
                    ScaleMode.ScaleAndCrop); // 2026-12-06 16:9: to the window's edges (RaidDemoApp.ViewFrame.cs) // phase 4.9: from the top (the top bar is gone)
            }
            else
            {
                // Authored fallback composition, never presented as an extracted original town.
                Fill(new Rect(0, 70, 1280, 660), new Color(.035f, .045f, .11f));

                for (int i = 0; i < 6; i++)
                {
                    float x = 58 + i * 232;
                    Fill(new Rect(x, 140, 42, 390), new Color(.12f, .15f, .24f));
                    Fill(new Rect(x + 5, 146, 4, 374), new Color(.32f, .4f, .56f));
                    Outline(new Rect(x + 50, 170, 150, 300), new Color(.25f, .35f, .52f), 3);
                }

                Fill(new Rect(0, 520, 1280, 210), new Color(.095f, .105f, .17f));

                for (int y = 540; y < 730; y += 38)
                {
                    Fill(new Rect(0, y, 1280, 2), new Color(.25f, .27f, .36f));
                }

                for (int i = 0; i < 42; i++)
                {
                    Fill(new Rect(18 + (i * 137) % 1250, 92 + (i * 53) % 320, 2, 2), new Color(.65f, .78f, 1, .6f));
                }
            }
            // phase 4.9: the self-made title box ("태초의 경계" / "차원을 넘어, 인공신의 영역으로") is removed; the area name shows as the original
            //  town title on arrival (RaidDemoApp.UiTown.cs)
        }
    }
}

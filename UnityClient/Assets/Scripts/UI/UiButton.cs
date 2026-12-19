using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectDawn.UI
{
    // Phase 4.9: an original CNButton (xui UpImg / OverImg / DownImg / DisableImg, DownImgOffset, addImage* overlay: addImageIndex always, the over / down ones
    // on hover / press, disableAddImageIndex when disabled; ButtonName label with Up / Over / Down / Disable colours).
    public sealed class UiButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Image Face, Add;
        public Sprite Up, Over, Down, Disable;
        public Sprite Check;
        public bool Checked; // CNCheckBox: CheckImgIndex shown while Checked (up state)
        public Sprite AddOver, AddDown;
        public Sprite AddUp, AddDisable; // addImageIndex (always drawn, the icon on a round button) / disableAddImageIndex
        public Text Label;
        public Color LabelUp = Color.white, LabelOver = Color.white, LabelDown = Color.white, LabelDisable = Color.gray; // ButtonName
        public Vector2 FaceOffset, DownOffset;
        public Action Clicked;
        public Action<bool> Hovered;
        bool interactable = true, over, down;

        Vector2 slicedSize; // IsNinePatch buttons: the face keeps the control size (sliced sprites), no resize per state
        public void SlicedTo(UiAtlas atlas, float w, float h, string up, string over, string down, string disable, Vector4 border)
        {
            Up = atlas.Sprite(up, border);
            Over = atlas.Sprite(over, border);
            Down = atlas.Sprite(down, border);
            Disable = atlas.Sprite(disable, border);
            slicedSize = new Vector2(w, h);
            FaceOffset = Vector2.zero;
            Face.type = Image.Type.Sliced;
            Face.pixelsPerUnitMultiplier = 100;
            Face.sprite = null;
            Refresh();
        }

        public bool Interactable
        {
            get
            {
                return interactable;
            }
            set
            {
                if (interactable == value)
                {
                    return;
                }

                interactable = value;
                Refresh();
            }
        }

        public void Refresh()
        {
            if (Face == null)
            {
                return;
            }

            Sprite up = Checked && Check != null ? Check : Up;
            Sprite s = !interactable ? (Disable ?? up) : down && over ? (Down ?? Over ?? up) : over ? (Over ?? up) : up;

            if (Face.sprite != s)
            {
                Face.sprite = s;

                if (s != null)
                {
                    Face.rectTransform.sizeDelta = slicedSize != Vector2.zero
                        ? slicedSize
                        : new Vector2(s.rect.width, s.rect.height) / s.pixelsPerUnit;
                }
            }

            Face.rectTransform.anchoredPosition = new Vector2(FaceOffset.x, -FaceOffset.y) + (interactable && down && over
                ? new Vector2(DownOffset.x, -DownOffset.y)
                : Vector2.zero);

            if (Add != null)
            {
                Sprite a = !interactable ? AddDisable ?? AddUp : over ? (down ? AddDown ?? AddOver : AddOver) ?? AddUp : AddUp;
                Add.enabled = a != null;

                if (a != null && Add.sprite != a)
                {
                    Add.sprite = a;
                    Add.rectTransform.sizeDelta = new Vector2(a.rect.width, a.rect.height) / a.pixelsPerUnit;
                }
            }

            if (Label != null)
            {
                Label.color = !interactable ? LabelDisable : down && over ? LabelDown : over ? LabelOver : LabelUp;
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            Refresh();

            if (Hovered != null)
            {
                Hovered(true);
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = false;
            down = false;
            Refresh();

            if (Hovered != null)
            {
                Hovered(false);
            }
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            down = true;
            Refresh();
        }

        public void OnPointerUp(PointerEventData e)
        {
            down = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && interactable && Clicked != null)
            {
                Clicked();
            }
        }

        void OnDisable()
        {
            over = down = false;
            Refresh();
        }
    }
}

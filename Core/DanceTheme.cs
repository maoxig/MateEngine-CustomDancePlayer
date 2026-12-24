using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CustomDancePlayer
{
    // Share the host's UI materials. ThemeManager can recolor them in place,
    // including while a draft is open. Never write to a native material.
    internal static class DanceTheme
    {
        internal readonly struct Paint
        {
            private readonly Material material;
            private readonly Color tint;

            internal Paint(Material shared, int rgb, float brightness)
            {
                material = shared;
                tint = shared ? new Color(brightness, brightness, brightness) : new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
            }

            internal void Apply(Graphic graphic)
            {
                graphic.material = material ? material : null;
                graphic.color = tint;
            }
        }

        internal static Paint Frame, Card, Button, Active, Field, Well, Track, Fill, Knob, Thumb, Text, Muted, Check;
        internal static Sprite Shell, Handle, Box;
        internal static void Bind(MenuActions menus)
        {
            var shared = new Dictionary<string, Material>();
            var manager = ThemeManager.Instance;
            if (manager && manager.materials != null)
                foreach (var material in manager.materials)
                    if (material) shared[material.name] = material;
            Shell = Handle = Box = null;
            Transform frame = null;
            if (menus && menus.menuEntries != null)
            {
                foreach (var entry in menus.menuEntries)
                {
                    if (entry?.menu == null || entry.menu.name.IndexOf("setting", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (var image in entry.menu.GetComponentsInChildren<Image>(true))
                    {
                        if (!image.sprite || !image.material || image.material == image.defaultMaterial) continue;
                        string name = image.material.name;
                        shared[name] = image.material;
                        if (image.name == "OuterMenu" && image.type == Image.Type.Sliced) { Shell = image.sprite; frame = image.transform; }
                        if (image.sprite.name == "Box" && image.type == Image.Type.Sliced) Box = image.sprite;
                        if (image.name == "Handle" && (name == "White" || name == "Ui Scroll Bar")) Handle = image.sprite;
                    }
                    break;
                }
            }

            DanceBackdrop.Bind(frame);

            // Detect the actual skin, independent of the game build number.
            bool berry = shared.ContainsKey("Berry") && shared.ContainsKey("Shell");
            Paint Pick(string modern, string classic, int pink, int blue, float classicBrightness = 1f)
            {
                shared.TryGetValue(berry ? modern : classic, out var material);
                return new Paint(material, berry ? pink : blue, berry ? 1f : classicBrightness);
            }
            Frame = Pick("Shell", "Ui Background", 0x2b151f, 0x101320);
            Card = Pick("Card", "Ui Background", 0x3f222f, 0x121725, .83f);
            Well = Pick("Well", "Ui Text Input", 0x29131d, 0x0d111c, .56f);
            Button = Pick("Button", "Ui Buttons", 0x533140, 0x172031);
            Active = Pick("Berry", "Ui Buttons Off", 0xaa336a, 0x3e4660);
            Field = Pick("Well", "Ui Text Input", 0x29131d, 0x161f30);
            Track = Pick("Track", "Ui Slider Background", 0x654252, 0x424960);
            Fill = Pick("Pink", "Ui Slider Fill", 0xf55399, 0xdfe5ff);
            Knob = Pick("White", "Ui Scroll Bar", 0xfff9fc, 0x404861);
            Thumb = Pick("Bright", "Ui Scroll Bar", 0xff79b3, 0x414963);
            Text = Pick("White", "Ui Slider Fill", 0xfff9fc, 0xd5dbf2);
            Muted = Pick("Soft", "Ui Slider Fill", 0xffb8d7, 0xaab5d4, .81f);
            Check = Pick("Pink", "Ui Buttons On", 0xf55399, 0x596484);
        }

        internal static void Style(Image image, Paint paint, Sprite sprite = null)
        {
            paint.Apply(image);
            if (!sprite) sprite = Box ? Box : DanceUi.ControlSprite;
            if (!sprite) return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            if (sprite == Shell || sprite == Box) image.pixelsPerUnitMultiplier = 1.6f;
        }

        internal static void Select(Button button, bool selected)
        {
            (selected ? Active : Button).Apply(button.GetComponent<Image>());
        }
    }
}

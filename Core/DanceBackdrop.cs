using UnityEngine;
using UnityEngine.UI;

namespace CustomDancePlayer
{
    internal static class DanceBackdrop
    {
        private static Image wash;
        private static Graphic hearts;
        private static Texture squares;

        internal static void Bind(Transform frame)
        {
            wash = null;
            hearts = null;
            squares = null;
            if (!frame) return;
            foreach (Transform child in frame)
            {
                if (child.name == "Hearts") wash = child.GetComponent<Image>();
                if (child.name == "Floating Hearts" && child.childCount == 0)
                {
                    var graphic = child.GetComponent<Graphic>();
                    if (graphic && graphic.GetType().FullName == "MateEngine.Menus.MenuHeartParticles")
                        hearts = graphic;
                }
                if (child.name != "Particles") continue;
                foreach (var renderer in child.GetComponentsInChildren<Renderer>(true))
                {
                    var mat = renderer.sharedMaterial;
                    if (mat && mat.name == "PTex_Shelf_ForeGround") squares = mat.mainTexture;
                }
            }
        }

        internal static void Add(Transform panel, bool mini)
        {
            if (!wash && !hearts && !squares) return;
            var layer = DanceUi.Node("Backdrop", panel);
            var bounds = (RectTransform)layer.transform;
            DanceUi.Stretch(bounds);
            // Keep the animated graphic off the main layout canvas.
            layer.AddComponent<Canvas>();
            if (wash)
            {
                var header = DanceUi.Node("HeaderWash", bounds).AddComponent<Image>();
                header.sprite = wash.sprite;
                header.material = wash.material;
                header.color = wash.color;
                header.raycastTarget = false;
                var rect = header.rectTransform;
                rect.anchorMin = new Vector2(0,1);
                rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(0,mini ? 48 : 86);
            }

            if (hearts)
            {
                // This leaf is a single MaskableGraphic available only on newer hosts.
                var particles = Object.Instantiate(hearts, bounds, false);
                particles.raycastTarget = false;
                if (mini)
                {
                    // The native settings menu is much larger than the mini player.
                    var count = particles.GetType().GetField("count");
                    if (count != null && !count.IsInitOnly && count.GetValue(particles) is int n && n > 12)
                        count.SetValue(particles, 12);
                }
                var rect = particles.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
                rect.anchoredPosition = Vector2.zero;
                float scale = mini ? .42f : .65f;
                rect.sizeDelta = bounds.rect.size / scale;
                rect.localScale = new Vector3(scale, scale, 1);
            }
            else if (squares)
            {
                var dust = DanceUi.Node("ShelfDust",bounds).AddComponent<DanceShelfDust>();
                dust.texture = squares;
                dust.raycastTarget = false;
                DanceTheme.Muted.Apply(dust);
                DanceUi.Stretch(dust.rectTransform);
            }
        }
    }

    // The old menu renders its ParticleSystems with a camera and SpriteMask.
    // Use its texture on one overlay mesh so the MMD camera stays independent.
    internal sealed class DanceShelfDust : RawImage
    {
        private float phase;
        private void Update()
        {
            if (canvasRenderer.cull) return;
            phase += Mathf.Min(.05f, Time.unscaledDeltaTime);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            bool mini = r.height < 200;
            for (int i=0; i<(mini ? 13 : 46); i++)
            {
                bool near = i%3 == 0;
                float t = Mathf.Repeat(.39f + i*.618034f + phase*(near ? .04f : .022f), 1);
                float radius = (near ? 16 : 2.5f) * (.6f + .45f*Mathf.Sin(i*2.3f)) * (mini ? .55f : 1f);
                float x = Mathf.Lerp(r.xMin+31, r.xMax-31, Mathf.Repeat(i*.3379f+.15f,1)) + 6*Mathf.Sin(i+phase*.36f);
                float y = Mathf.Lerp(r.yMin+16, r.yMax-16, t);
                float angle = i + phase*.23f;
                var right = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle))*radius;
                var up = new Vector3(-right.y,right.x);
                var center = new Vector3(x,y);
                var tint = color;
                tint.a = Mathf.Sin(t*(float)System.Math.PI) * (near ? .085f : .18f);
                int start = mesh.currentVertCount;
                mesh.AddVert(center-right-up,tint,Vector2.zero);
                mesh.AddVert(center-right+up,tint,Vector2.up);
                mesh.AddVert(center+right+up,tint,Vector2.one);
                mesh.AddVert(center+right-up,tint,Vector2.right);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }
        }
    }
}

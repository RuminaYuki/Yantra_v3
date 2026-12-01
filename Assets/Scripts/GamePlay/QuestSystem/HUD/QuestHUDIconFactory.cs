using UnityEngine;

namespace SDFcl.GamePlay.QuestSystem
{
    // Procedural sprites so the HUD needs no image files. Inspector overrides on the controller still win.
    internal static class QuestHUDIconFactory
    {
        private static Sprite _yantraSeal;
        private static Sprite _clueEye;
        private static Sprite _combatDanger;
        private static Sprite _checkDone;
        private static Sprite _waypointDiamond;
        private static Sprite _offscreenChevron;
        private static Sprite _lineGradientLeft;
        private static Sprite _lineGradientRight;
        private static Sprite _softRing;
        private static Sprite _solidWhite;
        private static Sprite _checkBoxEmpty;
        private static Sprite _checkBoxTicked;
        private static Sprite _pipFilled;
        private static Sprite _pipHollow;
        private static Sprite _dockBackdrop;
        private static Sprite _bannerBand;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _yantraSeal = null;
            _clueEye = null;
            _combatDanger = null;
            _checkDone = null;
            _waypointDiamond = null;
            _offscreenChevron = null;
            _lineGradientLeft = null;
            _lineGradientRight = null;
            _softRing = null;
            _solidWhite = null;
            _checkBoxEmpty = null;
            _checkBoxTicked = null;
            _pipFilled = null;
            _pipHollow = null;
            _dockBackdrop = null;
            _bannerBand = null;
        }

        public static Sprite GetIcon(QuestHUDIconType type)
        {
            switch (type)
            {
                case QuestHUDIconType.ClueEye:      return ClueEye;
                case QuestHUDIconType.CombatDanger: return CombatDanger;
                case QuestHUDIconType.CheckDone:    return CheckDone;
                default:                            return YantraSeal;
            }
        }

        public static Sprite YantraSeal => _yantraSeal != null ? _yantraSeal : (_yantraSeal = BuildYantraSeal(128));
        public static Sprite ClueEye => _clueEye != null ? _clueEye : (_clueEye = BuildClueEye(128));
        public static Sprite CombatDanger => _combatDanger != null ? _combatDanger : (_combatDanger = BuildCombatDanger(128));
        public static Sprite CheckDone => _checkDone != null ? _checkDone : (_checkDone = BuildCheckDone(128));
        public static Sprite WaypointDiamond => _waypointDiamond != null ? _waypointDiamond : (_waypointDiamond = BuildWaypointDiamond(96));
        public static Sprite OffscreenChevron => _offscreenChevron != null ? _offscreenChevron : (_offscreenChevron = BuildChevron(64));
        public static Sprite LineGradientLeft => _lineGradientLeft != null ? _lineGradientLeft : (_lineGradientLeft = BuildHorizontalGradient(128, false));
        public static Sprite LineGradientRight => _lineGradientRight != null ? _lineGradientRight : (_lineGradientRight = BuildHorizontalGradient(128, true));
        public static Sprite SoftRing => _softRing != null ? _softRing : (_softRing = BuildSoftRing(256));
        public static Sprite SolidWhite => _solidWhite != null ? _solidWhite : (_solidWhite = BuildSolidWhite());
        public static Sprite CheckBoxEmpty => _checkBoxEmpty != null ? _checkBoxEmpty : (_checkBoxEmpty = BuildCheckBox(48, false));
        public static Sprite CheckBoxTicked => _checkBoxTicked != null ? _checkBoxTicked : (_checkBoxTicked = BuildCheckBox(48, true));
        public static Sprite PipFilled => _pipFilled != null ? _pipFilled : (_pipFilled = BuildPip(32, true));
        public static Sprite PipHollow => _pipHollow != null ? _pipHollow : (_pipHollow = BuildPip(32, false));
        public static Sprite DockBackdrop => _dockBackdrop != null ? _dockBackdrop : (_dockBackdrop = BuildDockBackdrop(256, 64));
        public static Sprite BannerBand => _bannerBand != null ? _bannerBand : (_bannerBand = BuildBannerBand(256, 64));

        private static Sprite CreateSprite(Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.mipMapBias = -0.4f;
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D NewTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        private static float SmoothAlpha(float dist, float halfWidth, float aa)
        {
            return 1f - Mathf.Clamp01((Mathf.Abs(dist) - halfWidth) / aa);
        }

        private static float Smooth(float e0, float e1, float v)
        {
            float t = Mathf.Clamp01((v - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static Sprite BuildYantraSeal(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float rOuter = size * 0.42f;
            float rInner = size * 0.27f;
            float rDot = size * 0.085f;
            float stroke = size * 0.03f;
            float aa = 1.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c);
                    float dy = Mathf.Abs(y - c);
                    float manhattan = dx + dy;
                    float euclid = Mathf.Sqrt(dx * dx + dy * dy);

                    float aOuter = SmoothAlpha(manhattan - rOuter, stroke, aa);
                    float aInner = SmoothAlpha(manhattan - rInner, stroke * 0.8f, aa) * 0.65f;
                    float aDot = 1f - Mathf.Clamp01((euclid - rDot) / aa);
                    float a = Mathf.Clamp01(Mathf.Max(aOuter, Mathf.Max(aInner, aDot)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildClueEye(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float halfW = size * 0.40f;
            float maxH = size * 0.22f;
            float stroke = size * 0.03f;
            float aa = 1.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - c) / halfW;
                    float dx = x - c;
                    float dy = y - c;
                    float euclid = Mathf.Sqrt(dx * dx + dy * dy);

                    float aCurve = 0f;
                    if (Mathf.Abs(nx) <= 1.05f)
                    {
                        float arch = Mathf.Max(0f, 1f - nx * nx) * maxH;
                        float dist = Mathf.Abs(Mathf.Abs(dy) - arch);
                        aCurve = 1f - Mathf.Clamp01((dist - stroke) / aa);
                        if (Mathf.Abs(nx) > 1f) aCurve *= Mathf.Clamp01(1f - (Mathf.Abs(nx) - 1f) / 0.05f);
                    }

                    float aIris = SmoothAlpha(euclid - size * 0.13f, stroke * 0.85f, aa) * 0.85f;
                    float aPupil = 1f - Mathf.Clamp01((euclid - size * 0.055f) / aa);
                    float a = Mathf.Clamp01(Mathf.Max(aCurve, Mathf.Max(aIris, aPupil)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildCombatDanger(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            Vector2 pTop = new Vector2(size * 0.5f, size * 0.86f);
            Vector2 pLeft = new Vector2(size * 0.12f, size * 0.18f);
            Vector2 pRight = new Vector2(size * 0.88f, size * 0.18f);
            Vector2 barTop = new Vector2(size * 0.5f, size * 0.62f);
            Vector2 barBot = new Vector2(size * 0.5f, size * 0.39f);
            Vector2 dotPos = new Vector2(size * 0.5f, size * 0.28f);

            float stroke = size * 0.03f;
            float aa = 1.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float dTri = Mathf.Min(
                        DistToSegment(p, pTop, pLeft),
                        Mathf.Min(DistToSegment(p, pTop, pRight), DistToSegment(p, pLeft, pRight)));
                    float dBar = DistToSegment(p, barTop, barBot);
                    float dDot = Vector2.Distance(p, dotPos);

                    float aTri = 1f - Mathf.Clamp01((dTri - stroke) / aa);
                    float aBar = 1f - Mathf.Clamp01((dBar - stroke * 0.9f) / aa);
                    float aDot = 1f - Mathf.Clamp01((dDot - stroke * 1.15f) / aa);
                    float a = Mathf.Clamp01(Mathf.Max(aTri, Mathf.Max(aBar, aDot)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildCheckDone(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float rOuter = size * 0.40f;
            Vector2 a = new Vector2(size * 0.32f, size * 0.50f);
            Vector2 b = new Vector2(size * 0.46f, size * 0.36f);
            Vector2 d = new Vector2(size * 0.70f, size * 0.64f);
            float stroke = size * 0.032f;
            float aa = 1.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float manhattan = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    float aDiamond = SmoothAlpha(manhattan - rOuter, stroke * 0.8f, aa) * 0.7f;
                    float dCheck = Mathf.Min(DistToSegment(p, a, b), DistToSegment(p, b, d));
                    float aCheck = 1f - Mathf.Clamp01((dCheck - stroke) / aa);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(aDiamond, aCheck)));
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildWaypointDiamond(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float rOuter = size * 0.37f;
            float rCore = size * 0.13f;
            float stroke = size * 0.036f;
            float aa = 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float m = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    float aFrame = SmoothAlpha(m - rOuter, stroke, aa);
                    float aCore = 1f - Mathf.Clamp01((m - rCore) / aa);
                    float aFg = Mathf.Clamp01(Mathf.Max(aFrame, aCore));
                    float aBg = (1f - Mathf.Clamp01((m - rOuter) / aa)) * 0.55f;

                    float outA = aFg + aBg * (1f - aFg);
                    float rgb = outA > 0.001f ? aFg / outA : 0f;
                    pixels[y * size + x] = new Color(rgb, rgb, rgb, outA);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildChevron(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            Vector2 top = new Vector2(size * 0.5f, size * 0.78f);
            Vector2 left = new Vector2(size * 0.22f, size * 0.34f);
            Vector2 right = new Vector2(size * 0.78f, size * 0.34f);
            float stroke = size * 0.055f;
            float aa = 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Mathf.Min(DistToSegment(p, top, left), DistToSegment(p, top, right));
                    float a = 1f - Mathf.Clamp01((d - stroke) / aa);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildHorizontalGradient(int width, bool fadeRight)
        {
            var tex = NewTex(width, 4);
            var pixels = new Color[width * 4];
            for (int x = 0; x < width; x++)
            {
                float t = (float)x / (width - 1);
                float a = fadeRight ? (1f - t) : t;
                a = Mathf.Pow(a, 1.4f);
                for (int y = 0; y < 4; y++)
                    pixels[y * width + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildSoftRing(int size)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float r = size * 0.44f;
            float band = size * 0.025f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    float dist = Mathf.Abs(d - r);
                    float a = Mathf.Clamp01(1f - dist / band);
                    a *= a;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildSolidWhite()
        {
            var tex = NewTex(4, 4);
            var pixels = new Color[16];
            for (int i = 0; i < 16; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildCheckBox(int size, bool ticked)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float half = size * 0.36f;
            float stroke = size * 0.05f;
            float aa = 1.2f;
            Vector2 a = new Vector2(size * 0.29f, size * 0.52f);
            Vector2 b = new Vector2(size * 0.44f, size * 0.36f);
            Vector2 d = new Vector2(size * 0.74f, size * 0.70f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cheb = Mathf.Max(Mathf.Abs(x - c), Mathf.Abs(y - c));
                    float aFrame = SmoothAlpha(cheb - half, stroke, aa);
                    float alpha = aFrame;
                    if (ticked)
                    {
                        float aFill = (1f - Mathf.Clamp01((cheb - half) / aa)) * 0.25f;
                        Vector2 p = new Vector2(x, y);
                        float dc = Mathf.Min(DistToSegment(p, a, b), DistToSegment(p, b, d));
                        float aCheck = 1f - Mathf.Clamp01((dc - stroke * 1.3f) / aa);
                        alpha = Mathf.Max(alpha, Mathf.Max(aFill, aCheck));
                    }
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildPip(int size, bool filled)
        {
            var tex = NewTex(size, size);
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            float r = size * 0.42f;
            float stroke = size * 0.07f;
            float aa = 1.2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float m = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    float a = filled
                        ? 1f - Mathf.Clamp01((m - r) / aa)
                        : SmoothAlpha(m - (r - stroke), stroke, aa);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildDockBackdrop(int width, int height)
        {
            var tex = NewTex(width, height);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float fy = Smooth(0f, 0.32f, v) * Smooth(1f, 0.68f, v);
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / (width - 1);
                    float fx = Mathf.Pow(1f - u, 1.5f) * Smooth(0f, 0.06f, u);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, fx * fy);
                }
            }
            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static Sprite BuildBannerBand(int width, int height)
        {
            var tex = NewTex(width, height);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float fy = Smooth(0f, 0.42f, v) * Smooth(1f, 0.58f, v);
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / (width - 1);
                    float fx = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.65f);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, fx * fy);
                }
            }
            tex.SetPixels(pixels);
            return CreateSprite(tex);
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}

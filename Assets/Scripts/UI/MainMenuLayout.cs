using UnityEngine;

namespace SolarSystemAR
{
    // Positions are in canvas space, with the origin and insets supplied by the caller.
    public readonly struct MainMenuLayout
    {
        public readonly bool Landscape;
        public readonly Rect Illustration, Title, Instruction, Button;

        public MainMenuLayout(Rect safe)
        {
            Landscape = safe.width > safe.height;
            float w = safe.width, h = safe.height;
            if (Landscape)
            {
                // Keep the whole card above the bottom edge, including on wide phones.
                float artWidth = Mathf.Min(w * .52f, h * .84f);
                float artCenter = safe.xMin + w * .26f;
                Illustration = Centered(artCenter, safe.center.y, artWidth, artWidth * MainMenuArtwork.Aspect);

                float center = safe.xMin + w * .752f;
                float column = Mathf.Min(w * .426f, h * .96f);
                float spacing = Mathf.Min(h, column * 1.38f);
                float buttonHeight = Mathf.Clamp(column * .204f, h * .139f, h * .18f);
                Title = Centered(center, safe.center.y + spacing * .154f, column, column * .18f);
                Instruction = Centered(center, safe.center.y - spacing * .002f, column * .99f, column * .08f);
                Button = Centered(center, safe.center.y - spacing * .204f, column * .935f, buttonHeight);
            }
            else
            {
                // Use the 9:16 composition as the baseline. Extra height belongs to
                // the sky and the breathing room around the controls, never the globe.
                float unit = Mathf.Min(w, h / 1.777f);
                float extra = h - 1.777f * unit;
                float center = safe.center.x;
                float bottom = safe.yMin + .083f * unit + extra * .22f;
                Button = Centered(center, bottom + .086f * unit, .82f * unit, .172f * unit);
                Instruction = Centered(center, bottom + .263f * unit + extra * .12f, unit * .802f, unit * .063f);
                Title = Centered(center, bottom + .377f * unit + extra * .19f, unit * .831f, unit * .15f);
                float top = safe.yMax - extra * .49f;
                Illustration = new Rect(center - unit * .5f, top - unit * MainMenuArtwork.Aspect,
                    unit, unit * MainMenuArtwork.Aspect);
            }
        }

        private static Rect Centered(float x, float y, float width, float height) =>
            new Rect(x - width / 2, y - height / 2, width, height);
    }
}

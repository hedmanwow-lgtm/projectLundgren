using UnityEngine;

namespace CSManager.Game
{
    /// <summary>Dark esports-style IMGUI skin built in code (no assets needed).</summary>
    public class UiStyles
    {
        public static readonly Color Accent = new Color(0.98f, 0.62f, 0.16f);

        public readonly GUIStyle Title, H2, Body, BodyRich, Small, ColHead, Center;
        public readonly GUIStyle Panel, Header, HeaderTitle, Row, Card, Toast;
        public readonly GUIStyle Button, PrimaryButton, SmallButton, LinkButton, Tab, Field;
        public readonly GUIStyle Score, ScoreTeamLeft, ScoreTeamRight, BarBack, BarFill;

        public UiStyles()
        {
            var panelTex = Tex(new Color(0.11f, 0.12f, 0.15f, 0.93f));
            var headerTex = Tex(new Color(0.05f, 0.06f, 0.08f, 0.96f));
            var rowTex = Tex(new Color(1f, 1f, 1f, 0.03f));
            var rowHover = Tex(new Color(1f, 1f, 1f, 0.07f));
            var btnTex = Tex(new Color(0.22f, 0.24f, 0.29f));
            var btnHover = Tex(new Color(0.29f, 0.32f, 0.38f));
            var accentTex = Tex(Accent);
            var accentHover = Tex(Accent * 1.12f);
            var cardTex = Tex(new Color(0.17f, 0.18f, 0.22f, 0.98f));

            Title = Text(46, FontStyle.Bold, Accent);
            H2 = Text(22, FontStyle.Bold, Color.white);
            H2.margin = new RectOffset(0, 0, 6, 6);
            Body = Text(17, FontStyle.Normal, new Color(0.86f, 0.88f, 0.9f));
            BodyRich = new GUIStyle(Body) { richText = true, wordWrap = true };
            Small = Text(14, FontStyle.Normal, new Color(0.65f, 0.68f, 0.72f));
            Small.wordWrap = true;
            ColHead = Text(13, FontStyle.Bold, new Color(0.55f, 0.58f, 0.62f));
            Center = new GUIStyle(BodyRich) { alignment = TextAnchor.MiddleCenter };

            Panel = new GUIStyle { normal = { background = panelTex }, border = new RectOffset(2, 2, 2, 2) };
            Header = new GUIStyle { normal = { background = headerTex } };
            HeaderTitle = Text(28, FontStyle.Normal, Color.white);
            HeaderTitle.richText = true;
            Row = new GUIStyle { normal = { background = rowTex }, hover = { background = rowHover }, margin = new RectOffset(0, 0, 1, 1), padding = new RectOffset(4, 4, 3, 3) };
            Card = new GUIStyle { normal = { background = cardTex }, padding = new RectOffset(14, 14, 10, 10) };
            Toast = new GUIStyle(BodyRich) { alignment = TextAnchor.MiddleCenter, normal = { background = cardTex, textColor = Color.white } };

            Button = new GUIStyle(Body)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { background = btnTex, textColor = Color.white },
                hover = { background = btnHover, textColor = Color.white },
                active = { background = accentTex, textColor = Color.black },
                padding = new RectOffset(10, 10, 6, 6),
                margin = new RectOffset(4, 4, 2, 2),
            };
            PrimaryButton = new GUIStyle(Button)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 19,
                normal = { background = accentTex, textColor = Color.black },
                hover = { background = accentHover, textColor = Color.black },
            };
            SmallButton = new GUIStyle(Button) { fontSize = 14, padding = new RectOffset(6, 6, 2, 2) };
            LinkButton = new GUIStyle(BodyRich)
            {
                hover = { textColor = Accent },
                active = { textColor = Accent },
            };
            Tab = new GUIStyle(Button)
            {
                onNormal = { background = accentTex, textColor = Color.black },
                onHover = { background = accentHover, textColor = Color.black },
                onActive = { background = accentTex, textColor = Color.black },
            };
            Field = new GUIStyle(Body) { normal = { background = btnTex, textColor = Color.white }, focused = { background = btnHover, textColor = Color.white }, padding = new RectOffset(8, 8, 4, 4) };

            Score = Text(56, FontStyle.Bold, Color.white);
            Score.alignment = TextAnchor.MiddleCenter;
            ScoreTeamRight = Text(30, FontStyle.Bold, Color.white);
            ScoreTeamRight.alignment = TextAnchor.MiddleRight;
            ScoreTeamLeft = new GUIStyle(ScoreTeamRight) { alignment = TextAnchor.MiddleLeft };
            BarBack = new GUIStyle { normal = { background = Tex(new Color(1f, 1f, 1f, 0.08f)) } };
            BarFill = new GUIStyle { normal = { background = accentTex } };
        }

        private static GUIStyle Text(int size, FontStyle style, Color color)
        {
            return new GUIStyle
            {
                fontSize = size,
                fontStyle = style,
                normal = { textColor = color },
                wordWrap = false,
                padding = new RectOffset(2, 2, 3, 3),
                alignment = TextAnchor.MiddleLeft,
            };
        }

        private static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}

using System.Linq;
using HospitalVR.Learning;
using HospitalVR.RCP;
using TMPro;
using UnityEditor;
using UnityEngine;
using static HospitalVR.Editor.MenuRedesignSetup;

namespace HospitalVR.Editor
{
    /// <summary>
    /// Rediseña la pantalla de la estación RCP (PantallaRCP/Panel): tres pasos ilustrados cuando está inactiva,
    /// y durante la práctica contador, indicador de ritmo (zona verde 100-120) y barra de tiempo.
    /// Se ejecuta desde MenuRedesignSetup.Apply o por separado con el menú de Hospital VR.
    /// </summary>
    public static class RcpScreenSetup
    {
        const string GroupName = "Interfaz";

        [MenuItem("Hospital VR/Rediseñar pantalla RCP")]
        public static void ApplyFromMenu()
        {
            RcpFinalSetup.Guard();
            var flow = Object.FindAnyObjectByType<TrainingFlow>();
            EnsureShared(flow);
            Apply(flow);
            EditorUtility.SetDirty(flow.rcpPanel);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        }

        static readonly Color Dark = new Color(.043f, .078f, .110f, 1f);
        static readonly Color Green = new Color(.37f, .90f, .66f);

        public static void Apply(TrainingFlow flow)
        {
            var view = flow.rcpPanel;
            var panel = view.stateText.transform.parent;
            var old = panel.Find(GroupName); if (old) Object.DestroyImmediate(old.gameObject);
            var root = Group(panel, GroupName); root.localPosition = new Vector3(0, 0, -.026f);

            // Cabecera
            Plate("Cabecera", root, new Vector3(0, .385f, 0), new Vector2(1.06f, .11f), Surface, buttonSprite, -2);
            Style(view.stateText, new Vector3(-.105f, .385f, -.032f - .026f + .026f), new Vector2(.80f, .09f), .62f, TextAlignmentOptions.Left, Color.white, true);

            // Pulso del metrónomo, a la derecha de la cabecera.
            var pulse = panel.Find("Pulso");
            if (pulse)
            {
                pulse.localPosition = new Vector3(.47f, .385f, -.034f);
                var label = pulse.Find("Texto");
                if (label)
                {
                    label.localPosition = new Vector3(-.085f, 0, -.002f);
                    var t = label.GetComponent<TMP_Text>();
                    t.alignment = TextAlignmentOptions.Right; t.rectTransform.sizeDelta = new Vector2(.14f, .04f);
                    t.text = "RITMO";
                }
            }

            BuildIdle(root, view);
            BuildLive(root, view);
            // En Edit mode la escena queda como en reposo; RcpPanelView activa cada grupo según el estado.
            view.liveGroup.SetActive(false);
            view.counterGroup.SetActive(false);

            // Tarjeta de la indicación y aviso inferior
            Plate("TarjetaIndicacion", root, new Vector3(0, -.315f, 0), new Vector2(1.02f, .15f), Surface, buttonSprite, -2);
            Style(view.hintText, new Vector3(0, -.315f, -.032f), new Vector2(.94f, .13f), .34f, TextAlignmentOptions.Center, new Color(.96f, .98f, 1f), false);
            Style(view.noteText, new Vector3(0, -.42f, -.032f), new Vector2(1.02f, .06f), .19f, TextAlignmentOptions.Center, TextMuted, false);

            EditorUtility.SetDirty(view);
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true)) EditorUtility.SetDirty(t);
        }

        static void Style(TMP_Text t, Vector3 pos, Vector2 bounds, float size, TextAlignmentOptions align, Color color, bool bold)
        {
            t.rectTransform.localPosition = pos; t.rectTransform.sizeDelta = bounds;
            t.enableAutoSizing = true; t.fontSize = size; t.fontSizeMax = size; t.fontSizeMin = size * .7f;
            t.alignment = align; t.color = color; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Ellipsis;
            t.richText = true;
            t.fontStyle = bold ? t.fontStyle | FontStyles.Bold : t.fontStyle & ~FontStyles.Bold;
        }

        // ---------- Tres pasos ilustrados ----------
        static void BuildIdle(Transform root, RcpPanelView view)
        {
            var idle = Group(root, "Pasos");
            view.idleGroup = idle.gameObject;
            string[] texts =
            {
                "Ponte junto a la camilla",
                "Manos en el centro del pecho",
                "Sigue el ritmo del metrónomo",
            };
            for (int i = 0; i < 3; i++)
            {
                float y = .22f - i * .135f;
                var row = Group(idle, "Paso" + (i + 1)); row.localPosition = new Vector3(0, y, 0);
                Plate("Fila", row, Vector3.zero, new Vector2(1.02f, .115f), Surface, buttonSprite, -2);
                Plate("Insignia", row, new Vector3(-.45f, 0, -.002f), new Vector2(.082f, .082f), Accent, circleSprite, -1);
                Label(row, "Numero", new Vector3(-.45f, 0, -.008f), (i + 1).ToString(), .55f, new Vector2(.08f, .08f), Dark, bold: true);
                var icon = Group(row, "Icono"); icon.localPosition = new Vector3(-.33f, 0, -.002f);
                Plate("Tile", icon, Vector3.zero, new Vector2(.094f, .094f), Muted, buttonSprite, -1);
                Pictogram(icon, i);
                Label(row, "Texto", new Vector3(.12f, 0, -.008f), texts[i], .38f, new Vector2(.76f, .095f), Color.white, TextAlignmentOptions.Left, true);
            }
        }

        static void Pictogram(Transform icon, int kind)
        {
            Color a = Accent, w = Color.white;
            switch (kind)
            {
                case 0: // persona junto a la camilla
                    Plate("Cabeza", icon, new Vector3(-.016f, .026f, -.004f), new Vector2(.026f, .026f), w, circleSprite, 0);
                    Plate("Cuerpo", icon, new Vector3(-.016f, -.006f, -.004f), new Vector2(.034f, .044f), w, buttonSprite, 0);
                    Plate("Camilla", icon, new Vector3(.01f, -.03f, -.004f), new Vector2(.082f, .014f), a, buttonSprite, 0);
                    break;
                case 1: // manos sobre el pecho
                    Plate("Objetivo", icon, new Vector3(0, 0, -.004f), new Vector2(.074f, .074f), new Color(.18f, .77f, .71f, 1f), circleSprite, 0);
                    Plate("Centro", icon, new Vector3(0, 0, -.005f), new Vector2(.054f, .054f), Muted, circleSprite, 0);
                    Plate("ManoAbajo", icon, new Vector3(-.004f, -.004f, -.007f), new Vector2(.05f, .02f), a, buttonSprite, 0);
                    Plate("ManoArriba", icon, new Vector3(.004f, .014f, -.008f), new Vector2(.05f, .02f), w, buttonSprite, 0);
                    break;
                default: // ritmo
                    float[] h = { .026f, .05f, .074f, .05f, .026f };
                    for (int i = 0; i < 5; i++)
                        Plate("Barra" + i, icon, new Vector3(-.034f + i * .017f, 0, -.004f), new Vector2(.012f, h[i]), i == 2 ? w : a, buttonSprite, 0);
                    break;
            }
        }

        // ---------- Práctica en curso ----------
        static void BuildLive(Transform root, RcpPanelView view)
        {
            var live = Group(root, "Practica");
            view.liveGroup = live.gameObject;

            // Contador grande de compresiones
            var counter = Group(live, "Contador"); view.counterGroup = counter.gameObject;
            view.counterText = Label(counter, "Numero", new Vector3(0, .19f, -.01f), "0", 1.7f, new Vector2(.7f, .2f), Color.white, bold: true);
            view.counterText.enableAutoSizing = false; view.counterText.fontSize = 1.7f;
            // El número es más alto que sus límites: sin esto TMP lo trunca con "..." y no se ve nada.
            view.counterText.overflowMode = TextOverflowModes.Overflow; view.counterText.textWrappingMode = TextWrappingModes.NoWrap;
            view.counterCaption = Label(counter, "Leyenda", new Vector3(0, .085f, -.01f), "compresiones", .3f, new Vector2(.6f, .05f), TextMuted);

            // Indicador de ritmo: pista, zona verde y aguja
            var gaugeRoot = Group(live, "Ritmo"); gaugeRoot.localPosition = new Vector3(0, -.035f, 0);
            var gauge = gaugeRoot.gameObject.AddComponent<RcpRateGauge>();
            gauge.minRate = 60f; gauge.maxRate = 160f; gauge.zoneMin = view.session.targetRateMin; gauge.zoneMax = view.session.targetRateMax;
            gauge.trackWidth = .88f; gauge.inZone = Green; gauge.outZone = new Color(.97f, .76f, .36f);
            Plate("Pista", gaugeRoot, Vector3.zero, new Vector2(.90f, .05f), Muted, buttonSprite, -1);
            float zoneWidth = .88f * (gauge.zoneMax - gauge.zoneMin) / (gauge.maxRate - gauge.minRate);
            float zoneCenter = gauge.XForRate((gauge.zoneMin + gauge.zoneMax) * .5f);
            Plate("ZonaIdeal", gaugeRoot, new Vector3(zoneCenter, 0, -.003f), new Vector2(zoneWidth, .05f), Green, buttonSprite, 0);
            Label(gaugeRoot, "Lento", new Vector3(gauge.XForRate(78f), -.062f, -.006f), "Lento", .22f, new Vector2(.2f, .035f), TextMuted);
            Label(gaugeRoot, "Ideal", new Vector3(zoneCenter, -.062f, -.006f), "100-120 por min", .22f, new Vector2(.3f, .035f), new Color(.62f, .95f, .8f));
            Label(gaugeRoot, "Rapido", new Vector3(gauge.XForRate(142f), -.062f, -.006f), "Rápido", .22f, new Vector2(.2f, .035f), TextMuted);

            var needle = Group(gaugeRoot, "Aguja"); needle.localPosition = new Vector3(0, 0, -.01f);
            var stem = Plate("Eje", needle, Vector3.zero, new Vector2(.014f, .072f), Color.white, buttonSprite, 1);
            var head = Plate("Cabeza", needle, new Vector3(0, .046f, -.001f), new Vector2(.034f, .034f), Color.white, circleSprite, 1);
            gauge.needle = needle;
            gauge.needleParts = new[] { stem, head };
            view.gauge = gauge;

            // Barra de tiempo (o de manos colocadas durante la preparación)
            var bar = Group(live, "Barra"); bar.localPosition = new Vector3(-.09f, -.215f, 0);
            Plate("Fondo", bar, Vector3.zero, new Vector2(.76f, .036f), Muted, buttonSprite, -1);
            var fill = Plate("Relleno", bar, new Vector3(0, 0, -.003f), new Vector2(.74f, .028f), Accent, buttonSprite, 0);
            view.timeFill = fill; view.timeBarWidth = .74f;
            view.timeText = Label(live, "Tiempo", new Vector3(.385f, -.215f, -.01f), "", .3f, new Vector2(.24f, .05f), Color.white, TextAlignmentOptions.Right, true);
        }
    }
}

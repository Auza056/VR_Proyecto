using System.Linq;
using HospitalVR.Learning;
using HospitalVR.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using static HospitalVR.Editor.MenuRedesignSetup;

namespace HospitalVR.Editor
{
    /// <summary>
    /// Textos en lenguaje sencillo y mejor jerarquía visual para el manual, la recepción, el teléfono,
    /// el DEA y el caso B. Es reproducible: reaplicarlo no duplica nada.
    /// </summary>
    public static class PanelPolishSetup
    {
        const string ContentPath = "Assets/VR/Learning/ContenidoEducativo.asset";

        [MenuItem("Hospital VR/Aplicar textos sencillos y estilo de paneles")]
        public static void ApplyFromMenu()
        {
            RcpFinalSetup.Guard();
            var flow = Object.FindAnyObjectByType<TrainingFlow>();
            EnsureShared(flow);
            Apply(flow);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
        }

        public static void Apply(TrainingFlow flow)
        {
            ApplyManualContent(flow.content ? flow.content : AssetDatabase.LoadAssetAtPath<TrainingContent>(ContentPath));
            var root = flow.transform;

            // Recepción (caso A): título y alcance
            SetText(root, "Reconocer/Alcance", "Toca lo que harías, en orden. Después ve al teléfono para pedir ayuda.", size: .27f, color: TextMuted);
            Resize(root, "Reconocer/Caso", new Vector3(0, .13f, -.03f), new Vector2(1.2f, .26f), .42f);
            SetText(root, "CasoColapsoRecepcion/Identificacion", "RECEPCIÓN DE LA UNIVERSIDAD\nCASO A - ADULTO COLAPSADO");
            SetText(root, "CasoQueResponde/Identificacion", "SALA DE DESCANSO\nCASO B - PERSONA QUE RESPONDE");
            SetText(root, "CasoColapsoRecepcion/AdultoColapsado/ToraxDescubiertoEsquema/Esquema", "PECHO\nDESCUBIERTO");
            SetText(root, "Orientacion", "Entra en la zona azul para ver la estación.");

            // Teléfono, DEA y caso B
            Resize(root, "TelefonoSimulado/Llamada", new Vector3(0.02f, .165f, -.04f), new Vector2(1.0f, .34f), .40f);
            Resize(root, "CasoB_Interacciones/Titulo", new Vector3(0, .205f, -.03f), new Vector2(1.0f, .24f), .40f);
            SetText(root, "CasoB_Interacciones/Nota", "Si no responde o no respira con normalidad, es el caso A. Este caso B no necesita RCP.", size: .23f, color: TextMuted);
            var dea = root.Find("DEA_Simulado/Indicaciones/Mensajes");
            if (dea) Resize(root, "DEA_Simulado/Indicaciones/Mensajes", dea.localPosition, new Vector2(.66f, .22f), .30f);

            // Estación: letrero de la camilla
            var station = flow.session.transform.parent;
            var sign = station.Find("SenalCamillaPractica/Texto");
            if (sign && sign.TryGetComponent<TMP_Text>(out var signText)) { signText.text = "CAMILLA DE PRÁCTICA - RCP"; EditorUtility.SetDirty(signText); }
            var zone = station.Find("ZonaReanimador/Texto");
            if (zone && zone.TryGetComponent<TMP_Text>(out var zoneText)) { zoneText.text = zoneText.text.Replace("·", "-"); EditorUtility.SetDirty(zoneText); }

            // Botones del caso: mismos nombres de objeto, rótulos más claros.
            var captions = new System.Collections.Generic.Dictionary<string, string>
            {
                { "Tocar_ENTORNO SEGURO", "¿ES SEGURO?" }, { "Tocar_COMPROBAR RESPUESTA", "¿RESPONDE?" }, { "Tocar_OBSERVAR RESPIRACIÓN", "¿RESPIRA BIEN?" },
                { "Tocar_UBICACIÓN", "DI DÓNDE ESTÁS" }, { "Tocar_SITUACIÓN", "CUENTA QUÉ PASÓ" }, { "Tocar_TESTIGO + DEA", "PIDE UN DEA" },
                { "Tocar_ENTORNO", "¿ES SEGURO?" }, { "Tocar_RESPUESTA", "¿RESPONDE?" }, { "Tocar_RESPIRACIÓN", "¿RESPIRA BIEN?" },
                { "Tocar_PEDIR AYUDA", "PIDE AYUDA" }, { "Tocar_REINICIAR DEA", "REINICIAR DEA" },
            };
            foreach (var checklist in root.GetComponentsInChildren<TrainingChecklist>(true))
                if (captions.TryGetValue(checklist.name, out var caption))
                {
                    checklist.caption = caption;
                    if (checklist.label) { checklist.label.text = caption; EditorUtility.SetDirty(checklist.label); }
                    EditorUtility.SetDirty(checklist);
                }

            Fonts(root);
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) EditorUtility.SetDirty(t);
            flow.Refresh();
        }

        static void SetText(Transform root, string path, string text, float size = 0f, Color? color = null)
        {
            var t = root.Find(path);
            if (!t || !t.TryGetComponent<TMP_Text>(out var tmp)) return;
            tmp.text = text; tmp.richText = true;
            if (size > 0f) { tmp.enableAutoSizing = true; tmp.fontSize = size; tmp.fontSizeMax = size; tmp.fontSizeMin = size * .7f; }
            if (color.HasValue) tmp.color = color.Value;
            EditorUtility.SetDirty(tmp);
        }

        static void Resize(Transform root, string path, Vector3 localPosition, Vector2 bounds, float size)
        {
            var t = root.Find(path);
            if (!t || !t.TryGetComponent<TMP_Text>(out var tmp)) return;
            t.localPosition = localPosition; tmp.rectTransform.sizeDelta = bounds;
            tmp.enableAutoSizing = true; tmp.fontSize = size; tmp.fontSizeMax = size; tmp.fontSizeMin = size * .68f;
            tmp.alignment = TextAlignmentOptions.Center; tmp.richText = true; tmp.textWrappingMode = TextWrappingModes.Normal;
            EditorUtility.SetDirty(tmp);
        }

        static void Fonts(Transform root)
        {
            // El .ttf de Inter ya no está en el proyecto y su atlas estático no trae las letras con tilde ni "¿" "¡".
            // Se declara LiberationSans SDF como respaldo explícito para que esos caracteres salgan siempre del mismo sitio.
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback && fallback != font)
            {
                if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                if (!font.fallbackFontAssetTable.Contains(fallback))
                {
                    font.fallbackFontAssetTable.Add(fallback);
                    EditorUtility.SetDirty(font);
                }
            }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.font == font) continue;
                t.font = font; t.fontSharedMaterial = font.material;
            }
        }

        // ---------- Manual (seis páginas) ----------
        public static void ApplyManualContent(TrainingContent content)
        {
            if (!content) return;
            var so = new SerializedObject(content);
            so.FindProperty("scope").stringValue = "Es una práctica: los mandos no miden la fuerza ni qué tan hondo comprimes. No es una evaluación médica.";
            so.FindProperty("instructorReview").stringValue = "Antes de usarlo en una clase, un instructor debe revisar los pasos de reconocimiento, la llamada de ayuda, el DEA, el número de emergencias y la accesibilidad.";
            so.FindProperty("location").stringValue = "Recepción de la universidad, entrada principal, planta baja";
            so.FindProperty("contrastLocation").stringValue = "Sala de descanso de la universidad, caso B, habitación 3";
            so.FindProperty("emergencyLabel").stringValue = "Emergencias (simulación)";
            string[,] pages =
            {
                { "1 - Controles VR", "Agarra el manual con el botón GRIP y suéltalo para dejarlo. Toca PRUEBA con la otra mano.\nSi lo pierdes, toca RECUPERAR y vuelve al atril." },
                { "2 - Mira y comprueba", "Primero mira si es seguro acercarte. Háblale y toca sus hombros. Mira si respira con normalidad.\nSi no responde y no respira bien, o solo boquea, puede ser un paro cardíaco: pide ayuda." },
                { "3 - Pide ayuda", "Llama a emergencias. Di dónde estás y qué pasó. Pide que alguien traiga un DEA.\nEn el juego completas el teléfono, pero no llama de verdad. En una emergencia real, haz lo que te diga el operador." },
                { "4 - Pon las manos", "Pon una mano sobre la otra en el centro del pecho, con los brazos rectos y los hombros encima.\nEn la estación, junta los mandos junto al marcador azul. La camilla es solo para practicar." },
                { "5 - Sigue el ritmo", "Empuja hacia abajo con cada pulso y deja que el pecho suba del todo. Ritmo: 100 a 120 por minuto.\nPrimero practicas con ayuda y luego haces el reto sin ayudas. La animación va a 110 por minuto." },
                { "6 - DEA de práctica", "Enciende el DEA y haz lo que te diga. Pon los dos parches en el pecho descubierto, como en el dibujo.\nNadie toca a la persona mientras analiza o descarga. Después, sigue con las compresiones.\nEs una simulación: tu instructor puede ajustarla." },
            };
            var list = so.FindProperty("pages");
            for (int i = 0; i < pages.GetLength(0) && i < list.arraySize; i++)
            {
                var page = list.GetArrayElementAtIndex(i);
                page.FindPropertyRelative("title").stringValue = pages[i, 0];
                page.FindPropertyRelative("instruction").stringValue = pages[i, 1];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
        }
    }
}

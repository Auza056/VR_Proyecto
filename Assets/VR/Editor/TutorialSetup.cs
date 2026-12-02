using System.IO;
using System.Linq;
using HospitalVR.Learning;
using HospitalVR.Presentation;
using HospitalVR.RCP;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static HospitalVR.Editor.MenuRedesignSetup;

namespace HospitalVR.Editor
{
    /// <summary>
    /// Construye en el editor el tutorial guiado (manos fantasma, panel, anillos y globo de diálogo)
    /// y lo enlaza con el menú. MenuRedesignSetup.Apply lo vuelve a ejecutar, así que reaplicar el
    /// rediseño no lo borra.
    /// </summary>
    public static class TutorialSetup
    {
        const string RootName = "TutorialGuiado";
        const string Folder = "Assets/VR/Learning/Tutorial";
        const string HandPrefabLeft = "Assets/VR/Hands/ManoLeft.prefab";
        const string HandPrefabRight = "Assets/VR/Hands/ManoRight.prefab";

        // Mundo (la camilla de la habitación 1 y el tórax en ~(0.03, 0.85, 0.93)).
        static readonly Vector3 ObservePosition = new Vector3(-.85f, 1.6f, .12f);
        // A ~1.4 m del punto de observación, al costado de la camilla: legible en el visor sin tapar las manos.
        static readonly Vector3 PanelPosition = new Vector3(.50f, 1.52f, .55f);
        static readonly Vector3 BubblePosition = new Vector3(.0f, 1.33f, 1.25f);
        static readonly Vector3 FloorRingCenter = new Vector3(.20f, .075f, .65f);

        const float PanelW = 1.06f, PanelH = .94f;
        static readonly Color TextGray = new Color(.66f, .72f, .78f);

        [MenuItem("Hospital VR/Construir tutorial guiado")]
        public static void ApplyFromMenu()
        {
            RcpFinalSetup.Guard();
            var flow = Object.FindAnyObjectByType<TrainingFlow>();
            EnsureShared(flow);
            Apply(flow, menu);
            EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
            EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        }

        public static GuidedTutorial Apply(TrainingFlow flow, TrainingMenu menuRef)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/VR/Learning", "Tutorial");
            var old = flow.transform.Find(RootName); if (old) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject(RootName).transform; root.SetParent(flow.transform, false);
            var tutorial = root.gameObject.AddComponent<GuidedTutorial>();
            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.loop = false; audio.spatialBlend = .6f; audio.minDistance = 1f; audio.maxDistance = 8f;
            tutorial.flow = flow; tutorial.menu = menuRef; tutorial.clickSource = audio;
            tutorial.height = menuRef ? menuRef.height : Object.FindAnyObjectByType<HospitalVR.Interaction.PlayerHeightCalibrator>();

            tutorial.observePoint = Anchor(root, "PuntoObservacion", ObservePosition);
            tutorial.panelAnchor = Anchor(root, "AnclaPanel", PanelPosition);
            tutorial.bubbleAnchor = Anchor(root, "AnclaGlobo", BubblePosition);

            var visuals = Group(root, "Visuales"); tutorial.visuals = visuals.gameObject;
            BuildHands(tutorial, visuals);
            BuildRings(tutorial, visuals, flow);
            BuildBubble(tutorial, visuals);
            BuildPanel(tutorial, visuals);

            visuals.gameObject.SetActive(false);
            // Paneles y letreros que compiten con la demostración: se ocultan mientras dura el tutorial.
            var station = flow.session.transform.parent;
            tutorial.hideDuringTutorial = new[]
            {
                flow.transform.Find("Orientacion")?.gameObject,
                station.Find("PantallaRCP")?.gameObject,
                station.Find("SenalCamillaPractica")?.gameObject,
            }.Where(g => g).ToArray();
            if (menuRef) { menuRef.tutorial = tutorial; EditorUtility.SetDirty(menuRef); }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) EditorUtility.SetDirty(t);
            EditorUtility.SetDirty(tutorial);
            return tutorial;
        }

        static Transform Anchor(Transform parent, string name, Vector3 world)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.position = world; return t;
        }

        // ---------- Manos fantasma ----------
        static Material GhostMaterial()
        {
            string path = Folder + "/ManoFantasma.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            var color = new Color(.25f, .92f, .86f, .55f);
            m.SetColor("_BaseColor", color); m.color = color;
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 1f); m.SetFloat("_Cull", 2f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildHands(GuidedTutorial tutorial, Transform parent)
        {
            var material = GhostMaterial();
            tutorial.leftHand = Hand(parent, HandPrefabLeft, "ManoFantasma_Izquierda", material);
            tutorial.rightHand = Hand(parent, HandPrefabRight, "ManoFantasma_Derecha", material);
        }

        static Transform Hand(Transform parent, string prefabPath, string name, Material material)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject instance;
            if (prefab)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                // Solo es una demostración: sin animador de dedos que lea los mandos ni colisiones.
                foreach (var animator in instance.GetComponentsInChildren<ControllerHandAnimator>(true)) Object.DestroyImmediate(animator);
                foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            }
            else
            {
                instance = SimpleHand(parent, name);
            }
            instance.name = name;
            instance.transform.SetParent(parent, false);
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            return instance.transform;
        }

        /// <summary>Mano estilizada (palma y dedos redondeados) por si falta el modelo de PolyOne.</summary>
        static GameObject SimpleHand(Transform parent, string name)
        {
            var root = new GameObject(name); root.transform.SetParent(parent, false);
            Prim(root.transform, PrimitiveType.Capsule, "Palma", new Vector3(0, 0, .05f), new Vector3(.085f, .03f, .09f), Quaternion.Euler(90, 0, 0));
            for (int i = 0; i < 4; i++)
                Prim(root.transform, PrimitiveType.Capsule, "Dedo" + i, new Vector3(-.03f + i * .02f, 0, .13f), new Vector3(.018f, .06f, .018f), Quaternion.Euler(90, 0, 0));
            Prim(root.transform, PrimitiveType.Capsule, "Pulgar", new Vector3(.055f, 0, .06f), new Vector3(.02f, .04f, .02f), Quaternion.Euler(90, 0, 35));
            return root;
        }

        static void Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = rot;
        }

        // ---------- Anillos ----------
        static Sprite RingSprite()
        {
            string path = UiFolderPath + "/Anillo.png";
            if (!File.Exists(path))
            {
                const int size = 256; const float outer = 124f, thickness = 9f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size * .5f, size * .5f));
                    float edge = Mathf.Clamp01(outer - d + .5f) * Mathf.Clamp01(d - (outer - thickness) + .5f);
                    float glow = d < outer - thickness ? .12f * Mathf.Clamp01((d - (outer - thickness * 4f)) / (thickness * 3f)) : 0f;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(edge, glow)));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 256f; imp.alphaIsTransparency = true; imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Bilinear; imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        const string UiFolderPath = "Assets/VR/Presentation/UI";

        static SpriteRenderer Ring(Transform parent, string name, Vector3 position, Sprite sprite)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.position = position; go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sharedMaterial = spriteMat; sr.color = new Color(.18f, .77f, .71f, 1f); sr.sortingOrder = 5;
            sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;
            go.SetActive(false);
            return sr;
        }

        static void BuildRings(GuidedTutorial tutorial, Transform parent, TrainingFlow flow)
        {
            var sprite = RingSprite();
            tutorial.floorRing = Ring(parent, "AnilloSuelo", FloorRingCenter, sprite);
            var chest = flow.session.detector.chest.transform.position;
            tutorial.chestRing = Ring(parent, "AnilloPecho", new Vector3(chest.x, chest.y + .06f, chest.z), sprite);
        }

        // ---------- Globo de diálogo ----------
        static void BuildBubble(GuidedTutorial tutorial, Transform parent)
        {
            var bubble = Group(parent, "Globo"); bubble.position = BubblePosition;
            tutorial.bubble = bubble;
            const float w = .56f, h = .20f;
            var tail = Plate("ColaBorde", bubble, new Vector3(0, -h * .5f - .004f, .004f), new Vector2(.05f, .05f), Border, buttonSprite, -3);
            tail.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            var tailFill = Plate("Cola", bubble, new Vector3(0, -h * .5f + .004f, .001f), new Vector2(.04f, .04f), Bg, buttonSprite, -3);
            tailFill.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            Plate("Sombra", bubble, new Vector3(0, -.008f, .012f), new Vector2(w + .1f, h + .1f), new Color(0, 0, 0, .7f), shadowSprite, -4);
            Plate("Borde", bubble, new Vector3(0, 0, .003f), new Vector2(w + .012f, h + .012f), Border, panelSprite, -3);
            Plate("Fondo", bubble, Vector3.zero, new Vector2(w, h), Bg, panelSprite, -3);
            tutorial.bubbleText = Label(bubble, "Texto", new Vector3(0, 0, -.006f), "", .42f, new Vector2(w - .04f, h - .03f), Color.white, bold: true);
            tutorial.bubbleText.fontSizeMin = .3f;
        }

        // ---------- Panel ----------
        static void BuildPanel(GuidedTutorial tutorial, Transform parent)
        {
            var p = Group(parent, "Panel"); p.position = PanelPosition;
            p.rotation = Quaternion.LookRotation(Vector3.Scale(PanelPosition - ObservePosition, new Vector3(1, 0, 1)).normalized);
            tutorial.panel = p;

            Plate("Sombra", p, new Vector3(0, -.01f, .01f), new Vector2(PanelW + .16f, PanelH + .16f), new Color(0, 0, 0, .8f), shadowSprite, -4);
            Plate("Borde", p, new Vector3(0, 0, .003f), new Vector2(PanelW + .012f, PanelH + .012f), Border, panelSprite, -3);
            Plate("Fondo", p, Vector3.zero, new Vector2(PanelW, PanelH), Bg, panelSprite, -3);

            // Cabecera: "Paso N de 8" y nombre del tutorial
            Plate("Cabecera", p, new Vector3(0, .395f, -.002f), new Vector2(PanelW - .04f, .09f), Surface, buttonSprite, -2);
            tutorial.stepText = Label(p, "Paso", new Vector3(-.19f, .395f, -.006f), "Paso 1 de 8", .36f, new Vector2(.5f, .06f), Accent, TextAlignmentOptions.Left, true);
            Label(p, "Nombre", new Vector3(.27f, .395f, -.006f), "TUTORIAL GUIADO", .24f, new Vector2(.4f, .05f), TextMuted, TextAlignmentOptions.Right, true);

            tutorial.titleText = Label(p, "Titulo", new Vector3(0, .275f, -.006f), "", .62f, new Vector2(.98f, .12f), Color.white, bold: true);
            tutorial.bodyText = Label(p, "Cuerpo", new Vector3(0, .15f, -.006f), "", .42f, new Vector2(.94f, .14f), new Color(.88f, .93f, .97f));
            tutorial.bodyText.fontSizeMin = .3f;

            // Zona central: cuenta atrás / contador, tarjeta de tres ideas, o botones finales
            var count = Group(p, "Contador"); tutorial.countGroup = count.gameObject;
            tutorial.countNumber = Label(count, "Numero", new Vector3(0, -.02f, -.006f), "0", 1.6f, new Vector2(.7f, .17f), Accent, bold: true);
            tutorial.countNumber.enableAutoSizing = false; tutorial.countNumber.fontSize = 1.6f;
            // El número es más alto que sus límites: sin esto TMP lo trunca con "..." y no se ve nada.
            tutorial.countNumber.overflowMode = TextOverflowModes.Overflow; tutorial.countNumber.textWrappingMode = TextWrappingModes.NoWrap;
            tutorial.countCaption = Label(count, "Leyenda", new Vector3(0, -.115f, -.006f), "", .27f, new Vector2(.94f, .05f), TextMuted);

            var card = Group(p, "Tarjeta"); tutorial.cardGroup = card.gameObject;
            string[] ideas = { "Llama a emergencias", "Di dónde estás y qué pasa", "Pide que traigan un DEA" };
            tutorial.cardRows = new TMP_Text[3]; tutorial.cardBadges = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                float y = .04f - i * .082f;
                Plate("Fila" + i, card, new Vector3(0, y, -.002f), new Vector2(.94f, .07f), Surface, buttonSprite, -2);
                tutorial.cardBadges[i] = Plate("Insignia" + i, card, new Vector3(-.42f, y, -.004f), new Vector2(.052f, .052f), Accent, circleSprite, -1);
                Label(card, "Numero" + i, new Vector3(-.42f, y, -.01f), (i + 1).ToString(), .4f, new Vector2(.05f, .05f), new Color(.043f, .078f, .110f), bold: true);
                tutorial.cardRows[i] = Label(card, "Idea" + i, new Vector3(.04f, y, -.01f), ideas[i], .36f, new Vector2(.80f, .06f), Color.white, TextAlignmentOptions.Left, true);
            }

            var final = Group(p, "Final"); tutorial.finalGroup = final.gameObject;
            var practice = TutorialButton(final, "PRACTICAR AHORA", new Vector3(-.245f, -.04f, 0), new Vector2(.46f, .12f), .34f, Primary);
            var back = TutorialButton(final, "VOLVER AL MENÚ", new Vector3(.245f, -.04f, 0), new Vector2(.46f, .12f), .34f, Ready);
            UnityEventTools.AddPersistentListener(practice.onPressed, tutorial.PracticeNow);
            UnityEventTools.AddPersistentListener(back.onPressed, tutorial.BackToMenu);

            // Por qué, barra de progreso del paso y botones
            tutorial.whyText = Label(p, "Porque", new Vector3(0, -.205f, -.006f), "", .33f, new Vector2(.96f, .08f), TextGray);
            tutorial.whyText.fontSizeMin = .26f;
            var bar = Group(p, "Progreso"); bar.localPosition = new Vector3(0, -.275f, 0);
            Plate("Fondo", bar, new Vector3(0, 0, -.002f), new Vector2(.84f, .02f), Muted, buttonSprite, -1);
            tutorial.progressFill = Plate("Relleno", bar, new Vector3(0, 0, -.004f), new Vector2(.80f, .014f), Accent, buttonSprite, 0);
            tutorial.progressWidth = .80f;

            var size = new Vector2(.235f, .078f);
            var previous = TutorialButton(p, "ANTERIOR", new Vector3(-.375f, -.37f, 0), size, .31f, Ready);
            var pause = TutorialButton(p, "PAUSA", new Vector3(-.125f, -.37f, 0), size, .31f, Ready);
            var next = TutorialButton(p, "SIGUIENTE", new Vector3(.125f, -.37f, 0), size, .31f, Ready);
            var exit = TutorialButton(p, "SALIR", new Vector3(.375f, -.37f, 0), size, .31f, new Color(.42f, .17f, .19f));
            UnityEventTools.AddPersistentListener(previous.onPressed, tutorial.Previous);
            UnityEventTools.AddPersistentListener(pause.onPressed, tutorial.TogglePause);
            UnityEventTools.AddPersistentListener(next.onPressed, tutorial.Next);
            UnityEventTools.AddPersistentListener(exit.onPressed, tutorial.Exit);
            tutorial.pauseButton = pause.gameObject; tutorial.nextButton = next.gameObject;
            tutorial.pauseLabel = pause.GetComponentInChildren<TMP_Text>();
        }

        /// <summary>Botón táctil con el estilo del menú. El nombre del objeto no choca con los del menú.</summary>
        static RcpTouchButton TutorialButton(Transform parent, string caption, Vector3 pos, Vector2 size, float textSize, Color normal)
        {
            var b = TouchButton(parent, caption, pos, size, textSize);
            b.name = "Tocar_Tutorial_" + caption;
            b.normalColor = normal;
            if (normal.r > normal.g) { b.hoverColor = new Color(.62f, .24f, .26f); }
            return b;
        }
    }
}

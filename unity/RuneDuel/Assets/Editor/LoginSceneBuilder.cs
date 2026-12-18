using System.IO;
using RuneDuel.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace RuneDuel.EditorTools
{
    // Builds Assets/Scenes/Login.unity: the login screen laid out in the game's dark theme.
    // Run from the menu (Rune Duel > Rebuild Login Scene) after changing the layout here.
    public static class LoginSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/Login.unity";

        static readonly Color Background = Hex("#0b0e13");
        static readonly Color Card = Hex("#151a23");
        static readonly Color Field = Hex("#0f131a");
        static readonly Color Gold = Hex("#8aa4ff");
        static readonly Color Blue = Hex("#5b7cfa");
        static readonly Color Text = Hex("#e8ecf5");
        static readonly Color Faint = Hex("#7d8597");

        static TMP_DefaultControls.Resources ui;
        static TMP_FontAsset cinzel;

        static readonly string[] Classes = { "Flamecaller", "Frostwarden", "Fateweaver", "Gravebound" };

        // TextMeshPro needs its fonts and shaders in the project once.
        [MenuItem("Rune Duel/Import TextMeshPro Essentials")]
        public static void ImportTextMeshPro()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
        }

        [MenuItem("Rune Duel/Rebuild Login Scene")]
        public static void Build()
        {
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            ui = new TMP_DefaultControls.Resources { standard = sprite, background = sprite, inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd") };

            cinzel = EnsureFonts();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            cameraObject.transform.position = new Vector3(0, 0, -10);

            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            var canvasObject = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);   // phones first
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            var backdrop = NewImage("Background", canvasObject.transform, Background, false);
            Stretch(backdrop.rectTransform);

            // The card in the middle; its height follows what is inside it.
            var card = NewImage("Card", canvasObject.transform, Card, false);
            card.sprite = ui.standard;
            card.type = UnityEngine.UI.Image.Type.Sliced;
            var cardRect = card.rectTransform;
            cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(880, 0);
            Column(card.gameObject, 28, new RectOffset(56, 56, 64, 56));
            card.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            var title = NewText("Title", card.transform, "RUNE DUEL", 84, Gold, FontStyles.Bold);
            title.characterSpacing = 12;
            title.font = cinzel;
            NewText("Tagline", card.transform, "Roll the runes. Outguess your rival.", 32, Faint);

            // Log in and sign up.
            var form = new GameObject("FormPanel", typeof(RectTransform));
            form.transform.SetParent(card.transform, false);
            Column(form, 22, new RectOffset(0, 0, 12, 0));

            var tabs = new GameObject("Tabs", typeof(RectTransform));
            tabs.transform.SetParent(form.transform, false);
            var row = tabs.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = 14;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = false;
            Height(tabs, 96);
            var logInTab = NewButton("LogInTab", tabs.transform, "Log in", Blue, 34, out _);
            var signUpTab = NewButton("SignUpTab", tabs.transform, "Create account", Field, 34, out _);

            var heading = NewText("Heading", form.transform, "Welcome back, mage", 44, Text, FontStyles.Bold);
            var username = NewField("UsernameField", form.transform, "Username (3-20 letters, numbers or _)");
            var identifier = NewField("IdentifierField", form.transform, "Username or email");
            var password = NewField("PasswordField", form.transform, "Password");
            var submit = NewButton("SubmitButton", form.transform, "Log in", Blue, 40, out var submitLabel);
            Height(submit.gameObject, 124);
            submitLabel.fontStyle = FontStyles.Bold;
            var forgot = NewButton("ForgotButton", form.transform, "Forgot password?", Color.clear, 32, out var forgotLabel);
            forgotLabel.color = Gold;
            Height(forgot.gameObject, 72);
            var message = NewText("Message", form.transform, "", 30, Faint);
            message.textWrappingMode = TextWrappingModes.Normal;

            // Shown once signed in.
            var signedIn = new GameObject("SignedInPanel", typeof(RectTransform));
            signedIn.transform.SetParent(card.transform, false);
            Column(signedIn, 28, new RectOffset(0, 0, 12, 0));
            var welcome = NewText("Welcome", signedIn.transform, "", 40, Text);
            welcome.lineSpacing = 20;
            var logOut = NewButton("LogOutButton", signedIn.transform, "Log out", Field, 36, out _);
            Height(logOut.gameObject, 110);
            signedIn.SetActive(false);

            var classChoice = BuildClassChoice(canvasObject.transform);

            var screen = canvasObject.AddComponent<LoginScreen>();
            var so = new SerializedObject(screen);
            void Set(string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
            Set("logInTab", logInTab); Set("signUpTab", signUpTab);
            Set("formPanel", form); Set("heading", heading);
            Set("usernameField", username); Set("identifierField", identifier); Set("passwordField", password);
            Set("submitButton", submit); Set("submitLabel", submitLabel);
            Set("forgotButton", forgot); Set("forgotLabel", forgotLabel); Set("message", message);
            Set("signedInPanel", signedIn); Set("welcome", welcome); Set("logOutButton", logOut);
            Set("card", card.gameObject); Set("classChoice", classChoice);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            // The login scene is the first one a build starts in.
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene> { new(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Rune Duel: built " + ScenePath);
        }

        // "Choose your class": a full-screen panel with a 2 x 2 grid of class cards, filled in from the server.
        static ClassChoice BuildClassChoice(Transform canvas)
        {
            var panel = NewImage("ClassPanel", canvas, Background, true);
            Stretch(panel.rectTransform);
            Column(panel.gameObject, 22, new RectOffset(48, 48, 72, 48));

            var eyebrow = NewText("Eyebrow", panel.transform, "INITIATION RITE", 26, Gold, FontStyles.Bold);
            eyebrow.characterSpacing = 8;
            var heading = NewText("Heading", panel.transform, "Choose your class", 60, Text);
            heading.font = cinzel;
            NewText("Help", panel.transform, "Your path begins here. This choice is permanent for the season.", 28, Faint).textWrappingMode = TextWrappingModes.Normal;

            var gridObject = new GameObject("Grid", typeof(RectTransform));
            gridObject.transform.SetParent(panel.transform, false);
            var grid = gridObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = new Vector2(470, 600);
            grid.spacing = new Vector2(24, 24);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            var template = BuildClassCard(gridObject.transform);

            var details = NewText("Details", panel.transform, "Tap a class to see its runes.", 28, Text);
            details.textWrappingMode = TextWrappingModes.Normal;
            details.lineSpacing = 10;
            var choose = NewButton("ChooseButton", panel.transform, "Choose a class", Blue, 40, out var chooseLabel);
            Height(choose.gameObject, 124);
            chooseLabel.fontStyle = FontStyles.Bold;
            var message = NewText("Message", panel.transform, "", 28, Faint);
            message.textWrappingMode = TextWrappingModes.Normal;

            var choice = panel.gameObject.AddComponent<ClassChoice>();
            var so = new SerializedObject(choice);
            so.FindProperty("grid").objectReferenceValue = gridObject.transform;
            so.FindProperty("cardTemplate").objectReferenceValue = template;
            so.FindProperty("details").objectReferenceValue = details;
            so.FindProperty("chooseButton").objectReferenceValue = choose;
            so.FindProperty("chooseLabel").objectReferenceValue = chooseLabel;
            so.FindProperty("message").objectReferenceValue = message;
            var art = so.FindProperty("art");
            art.arraySize = Classes.Length;
            for (var i = 0; i < Classes.Length; i++)
            {
                var entry = art.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("className").stringValue = Classes[i];
                entry.FindPropertyRelative("portrait").objectReferenceValue = Portrait(Classes[i]);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            return choice;
        }

        static ClassCard BuildClassCard(Transform grid)
        {
            var background = NewImage("ClassCardTemplate", grid, Card, true);
            background.sprite = ui.standard;
            background.type = UnityEngine.UI.Image.Type.Sliced;
            var button = background.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = background;
            var outline = background.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Blue;
            outline.effectDistance = new Vector2(4, -4);
            Column(background.gameObject, 8, new RectOffset(20, 20, 20, 20));

            var portrait = NewImage("Portrait", background.transform, Color.white, false);
            portrait.preserveAspect = true;
            Height(portrait.gameObject, 280);
            var name = NewText("Name", background.transform, "Class", 38, Text, FontStyles.Bold);
            name.font = cinzel;
            var playstyle = NewText("Playstyle", background.transform, "Playstyle", 24, Gold);
            var rule = NewText("Rule", background.transform, "Core rule", 22, Faint);
            rule.textWrappingMode = TextWrappingModes.Normal;
            var runes = NewText("Runes", background.transform, "", 36, Gold);

            var card = background.gameObject.AddComponent<ClassCard>();
            var so = new SerializedObject(card);
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("background").objectReferenceValue = background;
            so.FindProperty("outline").objectReferenceValue = outline;
            so.FindProperty("portrait").objectReferenceValue = portrait;
            so.FindProperty("className").objectReferenceValue = name;
            so.FindProperty("playstyle").objectReferenceValue = playstyle;
            so.FindProperty("coreRule").objectReferenceValue = rule;
            so.FindProperty("runes").objectReferenceValue = runes;
            so.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }

        static Sprite Portrait(string className)
        {
            var path = $"Assets/Art/Characters/{className.ToLowerInvariant()}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // Cinzel for titles (as on the website), and Noto Sans Runic so rune symbols like ᚲ show in any text.
        static TMP_FontAsset EnsureFonts()
        {
            var ascii = new System.Text.StringBuilder();
            for (var c = 32; c < 127; c++) ascii.Append((char)c);
            var title = FontAsset("Assets/Art/Fonts/Cinzel-Bold.ttf", "Assets/Art/Fonts/Cinzel SDF.asset", ascii + "·…’");

            var runeChars = new System.Text.StringBuilder();
            for (var c = 0x16A0; c <= 0x16F8; c++) runeChars.Append((char)c);
            var runic = FontAsset("Assets/Art/Fonts/NotoSansRunic-Regular.ttf", "Assets/Art/Fonts/NotoSansRunic SDF.asset", runeChars.ToString());

            foreach (var font in new[] { TMP_Settings.defaultFontAsset, title })
            {
                if (font == null) continue;
                font.fallbackFontAssetTable ??= new System.Collections.Generic.List<TMP_FontAsset>();
                if (font.fallbackFontAssetTable.Contains(runic)) continue;
                font.fallbackFontAssetTable.Add(runic);
                EditorUtility.SetDirty(font);
            }
            AssetDatabase.SaveAssets();
            return title;
        }

        static TMP_FontAsset FontAsset(string fontPath, string assetPath, string characters)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            var asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.atlasTextures[0].name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.TryAddCharacters(characters, out _);
            // Static from here on, so playing the game never rewrites the font file.
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static void Column(GameObject go, float spacing, RectOffset padding)
        {
            var column = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            column.spacing = spacing;
            column.padding = padding;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
        }

        static void Height(GameObject go, float height)
        {
            var element = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
            element.minHeight = element.preferredHeight = height;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static UnityEngine.UI.Image NewImage(string name, Transform parent, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color, FontStyles style = FontStyles.Normal)
        {
            var go = TMP_DefaultControls.CreateText(ui);
            go.name = name;
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.fontStyle = style;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        static UnityEngine.UI.Button NewButton(string name, Transform parent, string text, Color color, float size, out TextMeshProUGUI label)
        {
            var go = TMP_DefaultControls.CreateButton(ui);
            go.name = name;
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            label = go.GetComponentInChildren<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = Color.white;
            label.raycastTarget = false;
            var button = go.GetComponent<UnityEngine.UI.Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
            button.colors = colors;
            Height(go, 96);
            return button;
        }

        static TMP_InputField NewField(string name, Transform parent, string hint)
        {
            var go = TMP_DefaultControls.CreateInputField(ui);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<UnityEngine.UI.Image>().color = Field;
            var field = go.GetComponent<TMP_InputField>();
            field.pointSize = 38;
            var typed = (TextMeshProUGUI)field.textComponent;
            typed.color = Text;
            typed.fontSize = 38;
            typed.alignment = TextAlignmentOptions.MidlineLeft;
            var placeholder = (TextMeshProUGUI)field.placeholder;
            placeholder.text = hint;
            placeholder.color = Faint;
            placeholder.fontSize = 38;
            placeholder.fontStyle = FontStyles.Normal;
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            var area = go.transform.Find("Text Area") as RectTransform;
            if (area != null) { area.offsetMin = new Vector2(32, 8); area.offsetMax = new Vector2(-32, -8); }
            Height(go, 112);
            return field;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.magenta;
    }
}

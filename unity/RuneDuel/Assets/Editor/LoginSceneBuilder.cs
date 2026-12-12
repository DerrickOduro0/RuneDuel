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

            var screen = canvasObject.AddComponent<LoginScreen>();
            var so = new SerializedObject(screen);
            void Set(string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
            Set("logInTab", logInTab); Set("signUpTab", signUpTab);
            Set("formPanel", form); Set("heading", heading);
            Set("usernameField", username); Set("identifierField", identifier); Set("passwordField", password);
            Set("submitButton", submit); Set("submitLabel", submitLabel);
            Set("forgotButton", forgot); Set("forgotLabel", forgotLabel); Set("message", message);
            Set("signedInPanel", signedIn); Set("welcome", welcome); Set("logOutButton", logOut);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            // The login scene is the first one a build starts in.
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene> { new(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Rune Duel: built " + ScenePath);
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

using RuneDuel.Server;
using TMPro;
using UnityEngine;

namespace RuneDuel.UI
{
    // The first screen: log in, create an account, or ask for a password reset email.
    // Once signed in it shows who you are; the next screens (class choice, the world) come from here.
    public class LoginScreen : MonoBehaviour
    {
        enum Mode { LogIn, SignUp, Forgot }

        [Header("Tabs")]
        [SerializeField] UnityEngine.UI.Button logInTab;
        [SerializeField] UnityEngine.UI.Button signUpTab;

        [Header("Form")]
        [SerializeField] GameObject formPanel;
        [SerializeField] TMP_Text heading;
        [SerializeField] TMP_InputField usernameField;
        [SerializeField] TMP_InputField identifierField;
        [SerializeField] TMP_InputField passwordField;
        [SerializeField] UnityEngine.UI.Button submitButton;
        [SerializeField] TMP_Text submitLabel;
        [SerializeField] UnityEngine.UI.Button forgotButton;
        [SerializeField] TMP_Text forgotLabel;
        [SerializeField] TMP_Text message;

        [Header("Screens")]
        [SerializeField] GameObject card;
        [SerializeField] ClassChoice classChoice;

        [Header("Signed in")]
        [SerializeField] GameObject signedInPanel;
        [SerializeField] TMP_Text welcome;
        [SerializeField] UnityEngine.UI.Button logOutButton;

        static readonly Color TabOn = new(0.357f, 0.486f, 0.980f);   // #5b7cfa
        static readonly Color TabOff = new(0.12f, 0.14f, 0.19f);
        static readonly Color Problem = new(1f, 0.55f, 0.55f);
        static readonly Color Note = new(0.72f, 0.76f, 0.86f);

        Mode mode = Mode.LogIn;
        bool busy;

        void Awake()
        {
            logInTab.onClick.AddListener(() => SetMode(Mode.LogIn));
            signUpTab.onClick.AddListener(() => SetMode(Mode.SignUp));
            forgotButton.onClick.AddListener(() => SetMode(mode == Mode.Forgot ? Mode.LogIn : Mode.Forgot));
            submitButton.onClick.AddListener(Submit);
            logOutButton.onClick.AddListener(LogOut);
            passwordField.contentType = TMP_InputField.ContentType.Password;
            passwordField.onSubmit.AddListener(_ => Submit());
        }

        async void Start()
        {
            SetMode(Mode.LogIn);
            if (!RuneDuelServer.SignedIn) { ShowForm(); return; }
            Say("Signing you back in...", false);
            await ShowSignedIn();
        }

        void SetMode(Mode next)
        {
            mode = next;
            heading.text = next switch { Mode.SignUp => "Create your account", Mode.Forgot => "Forgot your password?", _ => "Welcome back, mage" };
            usernameField.gameObject.SetActive(next == Mode.SignUp);
            passwordField.gameObject.SetActive(next != Mode.Forgot);
            ((TMP_Text)identifierField.placeholder).text = next == Mode.SignUp ? "Email" : "Username or email";
            identifierField.contentType = next == Mode.SignUp ? TMP_InputField.ContentType.EmailAddress : TMP_InputField.ContentType.Standard;
            submitLabel.text = next switch { Mode.SignUp => "Create account", Mode.Forgot => "Email me a reset link", _ => "Log in" };
            forgotLabel.text = next == Mode.Forgot ? "Back to log in" : "Forgot password?";
            forgotButton.gameObject.SetActive(next != Mode.SignUp);
            Paint(logInTab, next != Mode.SignUp);
            Paint(signUpTab, next == Mode.SignUp);
            Say("", false);
        }

        static void Paint(UnityEngine.UI.Button tab, bool on) => tab.targetGraphic.color = on ? TabOn : TabOff;

        async void Submit()
        {
            if (busy) return;
            var name = usernameField.text.Trim();
            var who = identifierField.text.Trim();
            var password = passwordField.text;

            if (who.Length == 0) { Say(mode == Mode.SignUp ? "Enter your email." : "Enter your username or email.", true); return; }
            if (mode == Mode.SignUp && name.Length == 0) { Say("Choose a username.", true); return; }
            if (mode != Mode.Forgot && password.Length == 0) { Say("Enter your password.", true); return; }

            SetBusy(true);
            Say("Talking to the server... the first time can take up to 30 seconds.", false);
            var result = mode switch
            {
                Mode.SignUp => await RuneDuelServer.SignUp(name, who, password),
                Mode.Forgot => await RuneDuelServer.ForgotPassword(who),
                _ => await RuneDuelServer.LogIn(who, password)
            };
            SetBusy(false);

            if (!result.Ok) { Say(result.Error, true); return; }
            if (mode == Mode.Forgot) { Say(result.Error, false); return; }   // the server's "a link is on its way" note
            passwordField.text = "";
            await ShowSignedIn();
        }

        async Awaitable ShowSignedIn()
        {
            var (profile, error) = await RuneDuelServer.Me();
            if (profile == null)
            {
                ShowForm();
                Say(RuneDuelServer.SignedIn ? error : "Please log in again.", true);
                return;
            }
            // New mages pick a class before anything else.
            if (string.IsNullOrEmpty(profile.className))
            {
                card.SetActive(false);
                await classChoice.Show(async () => await ShowSignedIn());
                return;
            }
            welcome.text = $"<size=120%><b>{profile.username}</b></size>\n{profile.className} · {profile.leagueName}\n{profile.coins} coins · {profile.gems} gems";
            card.SetActive(true);
            formPanel.SetActive(false);
            signedInPanel.SetActive(true);
        }

        void ShowForm()
        {
            classChoice.gameObject.SetActive(false);
            card.SetActive(true);
            signedInPanel.SetActive(false);
            formPanel.SetActive(true);
        }

        void LogOut()
        {
            RuneDuelServer.LogOut();
            ShowForm();
            SetMode(Mode.LogIn);
        }

        void SetBusy(bool on)
        {
            busy = on;
            submitButton.interactable = !on;
            if (on) submitLabel.text = "Please wait...";
            else SetLabelOnly();
        }

        void SetLabelOnly() => submitLabel.text = mode switch { Mode.SignUp => "Create account", Mode.Forgot => "Email me a reset link", _ => "Log in" };

        void Say(string text, bool problem)
        {
            message.text = text ?? "";
            message.color = problem ? Problem : Note;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using RuneDuel.Server;
using TMPro;
using UnityEngine;

namespace RuneDuel.UI
{
    // "Choose your class": shown after signing in when the player has no class yet.
    // The classes come from the server, so new runes or rule changes show up without a new build.
    public class ClassChoice : MonoBehaviour
    {
        [Serializable]
        public class ClassArt
        {
            public string className;
            public Sprite portrait;
        }

        [SerializeField] RectTransform grid;
        [SerializeField] ClassCard cardTemplate;
        [SerializeField] TMP_Text details;
        [SerializeField] UnityEngine.UI.Button chooseButton;
        [SerializeField] TMP_Text chooseLabel;
        [SerializeField] TMP_Text message;
        [SerializeField] ClassArt[] art;

        static readonly Color Problem = new(1f, 0.55f, 0.55f);
        static readonly Color Note = new(0.72f, 0.76f, 0.86f);

        readonly List<ClassCard> cards = new();
        RuneDuelServer.ClassInfo[] classes = new RuneDuelServer.ClassInfo[0];
        int picked = -1;
        bool busy;
        Action onChosen;

        void Awake()
        {
            cardTemplate.gameObject.SetActive(false);
            chooseButton.onClick.AddListener(Choose);
        }

        // Opens the screen; onDone runs once the class is saved.
        public async Awaitable Show(Action onDone)
        {
            onChosen = onDone;
            gameObject.SetActive(true);
            Pick(-1);
            if (classes.Length > 0) return;

            Say("Loading the classes...", false);
            var (content, error) = await RuneDuelServer.LoadContent();
            if (content?.classes == null || content.classes.Length == 0)
            {
                Say(error ?? "The server sent no classes. Try again in a moment.", true);
                return;
            }
            classes = content.classes;
            for (var i = 0; i < classes.Length; i++)
            {
                var card = Instantiate(cardTemplate, grid);
                card.gameObject.SetActive(true);
                card.name = classes[i].name;
                card.Fill(classes[i], ArtFor(classes[i].name));
                var index = i;
                card.Button.onClick.AddListener(() => Pick(index));
                cards.Add(card);
            }
            Say("", false);
        }

        Sprite ArtFor(string className)
        {
            foreach (var entry in art)
                if (string.Equals(entry.className, className, StringComparison.OrdinalIgnoreCase)) return entry.portrait;
            return null;
        }

        void Pick(int index)
        {
            picked = index;
            for (var i = 0; i < cards.Count; i++) cards[i].SetPicked(i == index);
            chooseButton.interactable = index >= 0 && !busy;
            if (index < 0)
            {
                details.text = "Tap a class to see its runes.";
                chooseLabel.text = "Choose a class";
                return;
            }
            var info = classes[index];
            var text = new StringBuilder($"<b>{info.name}</b> runes\n");
            foreach (var rune in info.runes) text.Append($"<size=130%>{rune.symbol}</size>  {rune.name}: {rune.meaning}\n");
            details.text = text.ToString().TrimEnd();
            chooseLabel.text = $"Choose {info.name}";
            Say("", false);
        }

        async void Choose()
        {
            if (busy || picked < 0) return;
            var info = classes[picked];
            busy = true;
            chooseButton.interactable = false;
            chooseLabel.text = "Saving...";
            var result = await RuneDuelServer.ChooseClass(info.name);
            busy = false;
            chooseButton.interactable = true;
            chooseLabel.text = $"Choose {info.name}";
            if (!result.Ok)
            {
                Say(result.Error, true);
                return;
            }
            gameObject.SetActive(false);
            onChosen?.Invoke();
        }

        void Say(string text, bool problem)
        {
            message.text = text ?? "";
            message.color = problem ? Problem : Note;
        }
    }
}

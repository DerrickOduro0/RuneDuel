using TMPro;
using UnityEngine;

namespace RuneDuel.UI
{
    // One class on the class choice screen: portrait, name, playstyle, rule and rune symbols.
    public class ClassCard : MonoBehaviour
    {
        [SerializeField] UnityEngine.UI.Button button;
        [SerializeField] UnityEngine.UI.Image background;
        [SerializeField] UnityEngine.UI.Outline outline;
        [SerializeField] UnityEngine.UI.Image portrait;
        [SerializeField] TMP_Text className;
        [SerializeField] TMP_Text playstyle;
        [SerializeField] TMP_Text coreRule;
        [SerializeField] TMP_Text runes;

        static readonly Color Normal = new(0.082f, 0.102f, 0.137f);   // #151a23
        static readonly Color Picked = new(0.114f, 0.149f, 0.251f);   // #1d2640

        public UnityEngine.UI.Button Button => button;

        public void Fill(Server.RuneDuelServer.ClassInfo info, Sprite art)
        {
            className.text = info.name;
            playstyle.text = info.playstyle;
            coreRule.text = info.coreRule;
            var symbols = new System.Text.StringBuilder();
            foreach (var rune in info.runes ?? new Server.RuneDuelServer.RuneInfo[0]) symbols.Append(rune.symbol).Append(' ');
            runes.text = symbols.ToString().TrimEnd();
            portrait.sprite = art;
            portrait.enabled = art != null;
            SetPicked(false);
        }

        public void SetPicked(bool picked)
        {
            background.color = picked ? Picked : Normal;
            outline.enabled = picked;
        }
    }
}

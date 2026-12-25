using System.Collections.Generic;
using LazyDude.Debugging;
using LazyDude.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Samples
{
    /// <summary>Health, stamina and messages. It only looks at attributes and listens to messages; nobody knows the HUD.</summary>
    [DefaultExecutionOrder(300), RequireComponent(typeof(UIDocument))]   // after the camera
    public class ArenaHud : MonoBehaviour
    {
        const float NoticeTime = 2.6f;

        [SerializeField, Required] Fighter player;
        [SerializeField, Required] ArenaGame game;

        readonly Dictionary<Fighter, VisualElement> enemyBars = new Dictionary<Fighter, VisualElement>();
        VisualElement root, health, healthLoss, stamina;
        VisualElement help, prompt;
        Label sips, notice, score, flaskKey, restKey;
        bool? forGamepad;
        float noticeUntil, lossWidth = 1f;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            health = root.Q("health");
            healthLoss = root.Q("health-loss");
            stamina = root.Q("stamina");
            sips = root.Q<Label>("sips");
            notice = root.Q<Label>("notice");
            prompt = root.Q("prompt");
            score = root.Q<Label>("score");
            help = root.Q("help");
            restKey = root.Q<Label>("rest-key");
            flaskKey = root.Q<Label>("flask-key");
            forGamepad = null;
            enemyBars.Clear();
            GameplayMessages.Listen<string>(this, ArenaTags.Notice, Show);
        }

        void Show(string text)
        {
            notice.text = text;
            noticeUntil = Time.time + NoticeTime;
        }

        void LateUpdate()
        {
            var stats = player.Stats;
            float share = stats.health / stats.maxHealth;
            // What was lost stays visible for a moment.
            lossWidth = share > lossWidth ? share : Mathf.MoveTowards(lossWidth, share, 0.35f * Time.deltaTime);
            health.style.width = Length.Percent(share * 100f);
            healthLoss.style.width = Length.Percent(lossWidth * 100f);
            stamina.style.width = Length.Percent(stats.stamina / stats.maxStamina * 100f);
            sips.text = $"{stats.sips.Current:0}";
            score.text = $"Felled {game.Current.kills}  ·  Deaths {game.Current.deaths}";
            notice.EnableInClassList("notice--shown", Time.time < noticeUntil);
            prompt.EnableInClassList("prompt--shown", game.CanRest);
            if (forGamepad != ArenaInput.OnGamepad) ShowKeys(ArenaInput.OnGamepad);
            foreach (var fighter in Fighter.All) if (fighter != player) UpdateBar(fighter);
        }

        /// <summary>Names the buttons of what the player holds now.</summary>
        void ShowKeys(bool gamepad)
        {
            forGamepad = gamepad;
            flaskKey.text = gamepad ? "X" : "R";
            restKey.text = gamepad ? "A" : "E";
            help.Clear();
            if (gamepad) Help("Left stick", "move, half for silent", "RB", "attack, or stab from behind", "B", "dodge", "X", "flask");
            else Help("W A S D", "move", "Shift", "silent walk", "Left mouse", "attack, or stab from behind", "Space", "dodge", "R", "flask", "Esc", "free the mouse");
            // A release build has neither.
            if (GameplayDebugger.Instance) Help("F1", "debugger");
            if (CheatMenu.Instance) Help("F4", "cheats");
        }

        void Help(params string[] keysAndActions)
        {
            for (int i = 0; i < keysAndActions.Length; i++)
            {
                var label = new Label(keysAndActions[i]);
                label.AddToClassList(i % 2 == 0 ? "key" : "action");
                help.Add(label);
            }
        }

        void UpdateBar(Fighter fighter)
        {
            if (!enemyBars.TryGetValue(fighter, out var bar))
            {
                bar = new VisualElement();
                bar.AddToClassList("enemy-bar");
                bar.Add(new VisualElement { name = "fill" });
                bar[0].AddToClassList("enemy-bar__fill");
                root.Add(bar);
                enemyBars.Add(fighter, bar);
            }
            var view = Camera.main;
            Vector3 head = fighter.Center + Vector3.up * 1.05f;
            float share = fighter.Stats.health / fighter.Stats.maxHealth;
            bool shown = view && share < 1f && share > 0f && view.WorldToViewportPoint(head).z > 0f;
            bar.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            var place = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, head, view);
            (bar.style.left, bar.style.top) = (place.x, place.y);
            bar[0].style.width = Length.Percent(share * 100f);
        }
    }
}

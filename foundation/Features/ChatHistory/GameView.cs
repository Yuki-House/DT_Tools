// 作用：在本机原生聊天输入面回填历史文本与读取已提交的输入；不发送消息或改变游戏状态。
using System;
using TMPro;
using UnityEngine;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal sealed class GameView
    {
        private readonly HistoryStore history;
        private readonly InputNavigation navigation;
        private readonly Func<bool> chatBar, tablet, typewriter;
        private TMP_InputField focused;
        private Func<bool> sourceEnabled;

        internal GameView(HistoryStore history, Func<bool> chatBar, Func<bool> tablet, Func<bool> typewriter)
        {
            this.history = history;
            navigation = new InputNavigation(history);
            this.chatBar = chatBar ?? throw new ArgumentNullException(nameof(chatBar));
            this.tablet = tablet ?? throw new ArgumentNullException(nameof(tablet));
            this.typewriter = typewriter ?? throw new ArgumentNullException(nameof(typewriter));
        }

        internal void AfterUpdate(object window, TMP_InputField input)
        {
            if (input == null || !input.isFocused || !input.isActiveAndEnabled || input.readOnly || !input.interactable ||
                window is UI_TrialChat trial && !trial.IsOpen ||
                window is UI_ChatDevicePopup device && device.IsReadOnly)
            {
                ResetFor(input);
                return;
            }
            if (!ReferenceEquals(focused, input))
            {
                Reset();
                focused = input;
                sourceEnabled = window is UI_ChatDevicePopup ? typewriter :
                    window is UI_TrialChat trialWindow && trialWindow.GetComponentInParent<UI_TrialEvent>(true) != null ? tablet : chatBar;
            }
            if (!sourceEnabled())
            {
                navigation.Reset();
                return;
            }
            if (!string.IsNullOrEmpty(Input.compositionString)) return;
            bool older = Input.GetKeyDown(KeyCode.UpArrow);
            if (!older && !Input.GetKeyDown(KeyCode.DownArrow)) return;

            bool isDevice = window is UI_ChatDevicePopup;
            if (!navigation.TryMove(isDevice ? Channel.InterphoneOpen : Channel.Global, older, input.text, out var replacement))
                return;
            input.text = replacement;
            input.MoveTextEnd(false);
        }

        internal void AfterSend(object window, TMP_InputField input, string before)
        {
            if (input == null || !string.IsNullOrEmpty(input.text) || string.IsNullOrWhiteSpace(before)) return;
            RecordSubmitted(window is UI_ChatDevicePopup ? Channel.InterphoneOpen : Channel.Global, input, before);
        }

        internal void RecordSubmitted(Channel channel, TMP_InputField input, string before)
        {
            if (string.IsNullOrWhiteSpace(before)) return;
            history.Record(channel, before);
            ResetFor(input);
        }

        internal void ResetFor(TMP_InputField input)
        {
            if (ReferenceEquals(focused, input) || focused == null) Reset();
        }

        internal void Reset()
        {
            focused = null;
            sourceEnabled = null;
            navigation.Reset();
        }
    }
}

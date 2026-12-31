// 作用：挂载聊天输入框并处理历史导航。
using DT_Tools.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace DT_Tools.Features.ChatHistory
{
    internal enum ChatHistorySource
    {
        ChatBar,
        Tablet,
        Interphone
    }

    internal static class ChatHistoryMounter
    {
        public static void BindExisting()
        {
            foreach (var chat in UnityEngine.Object.FindObjectsByType<UI_TrialChat>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Bind(chat);
            foreach (var popup in UnityEngine.Object.FindObjectsByType<UI_ChatDevicePopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Bind(popup);
        }

        public static void DisableExisting()
        {
            // Destroy 会延迟到帧尾；同帧重新启用时必须能复用原组件。
            foreach (var navigator in UnityEngine.Object.FindObjectsByType<ChatHistoryNavigator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                navigator.enabled = false;
        }

        public static void Bind(UI_TrialChat chat)
        {
            var input = Traverse.Create(chat).Field<TMP_InputField>("_input").Value;
            if (input == null)
                return;
            var source = chat.GetComponentInParent<UI_TrialEvent>(true) != null
                ? ChatHistorySource.Tablet
                : ChatHistorySource.ChatBar;
            Util.GetOrAddComponent<ChatHistoryNavigator>(input.gameObject).Bind(input, source, ChatHistoryChannel.GlobalChat);
        }

        public static void Bind(UI_ChatDevicePopup popup)
        {
            var input = Traverse.Create(popup).Field<TMP_InputField>("_input").Value;
            if (input != null)
                Util.GetOrAddComponent<ChatHistoryNavigator>(input.gameObject).Bind(input, ChatHistorySource.Interphone, ChatHistoryChannel.InterphoneOpen);
        }
    }

    internal sealed class ChatHistoryNavigator : MonoBehaviour
    {
        private TMP_InputField _input;
        private ChatHistorySource _source;
        private ChatHistoryChannel _channel;
        private HistoryCursor _cursor;

        public void Bind(TMP_InputField input, ChatHistorySource source, ChatHistoryChannel channel)
        {
            _input = input;
            _source = source;
            _channel = channel;
            enabled = true;
        }

        private void OnEnable()
        {
            _cursor = default;
        }

        private void OnDisable()
        {
            _cursor = default;
        }

        private void Update()
        {
            if (!Engine.Enabled<ChatHistoryFeature>() || !IsSourceEnabled())
                return;
            if (_input == null)
                return;
            if (!_input.isFocused)
            {
                if (_cursor.Active)
                    _cursor = default;
                return;
            }
            if (!string.IsNullOrEmpty(Input.compositionString))
                return;
            if (Input.GetKeyDown(KeyCode.UpArrow))
                Browse(true);
            else if (Input.GetKeyDown(KeyCode.DownArrow))
                Browse(false);
        }

        private bool IsSourceEnabled()
        {
            switch (_source)
            {
                case ChatHistorySource.ChatBar: return ChatHistoryFeature.ChatBar;
                case ChatHistorySource.Tablet: return ChatHistoryFeature.Tablet;
                default: return ChatHistoryFeature.Typewriter;
            }
        }

        private void Browse(bool older)
        {
            if (_cursor.TryMove(ChatHistoryStore.Entries(_channel), older, _input.text, out var text))
            {
                _input.text = text;
                _input.MoveTextEnd(false);
            }
        }
    }
}

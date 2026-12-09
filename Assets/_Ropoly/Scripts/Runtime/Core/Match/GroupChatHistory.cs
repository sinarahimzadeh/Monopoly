using System;
using System.Collections.Generic;
using System.Text;

namespace Ropoly.Core.Match
{
    [Serializable]
    public sealed class ChatMessageEntry
    {
        public ChatMessageEntry(
            int senderPlayerIndex,
            string senderDisplayName,
            string text,
            DateTimeOffset timestampUtc,
            bool isSystem = false)
        {
            SenderPlayerIndex = senderPlayerIndex;
            SenderDisplayName = senderDisplayName ?? string.Empty;
            Text = text ?? string.Empty;
            TimestampUtc = timestampUtc;
            IsSystem = isSystem;
        }

        public int SenderPlayerIndex { get; }
        public string SenderDisplayName { get; }
        public string Text { get; }
        public DateTimeOffset TimestampUtc { get; }
        public bool IsSystem { get; }
    }

    /// <summary>
    /// Bounded, deterministic rolling group chat history shared across local and online matches.
    /// </summary>
    public sealed class GroupChatHistory
    {
        public const int DefaultMaxEntries = 80;
        public const int MaxMessageLength = 140;

        private readonly int _maxEntries;
        private readonly List<ChatMessageEntry> _entries = new();

        public GroupChatHistory(int maxEntries = DefaultMaxEntries)
        {
            _maxEntries = Math.Max(1, maxEntries);
        }

        public IReadOnlyList<ChatMessageEntry> Entries => _entries;

        public static string SanitizeMessage(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(Math.Min(rawText.Length, MaxMessageLength));
            bool previousWasSpace = true;

            for (int i = 0; i < rawText.Length; i++)
            {
                char ch = rawText[i];
                if (ch == '\r' || ch == '\n' || ch == '\t')
                {
                    ch = ' ';
                }
                else if (char.IsControl(ch))
                {
                    continue;
                }

                if (ch == ' ')
                {
                    if (previousWasSpace)
                    {
                        continue;
                    }

                    previousWasSpace = true;
                }
                else
                {
                    previousWasSpace = false;
                }

                builder.Append(ch);
                if (builder.Length >= MaxMessageLength)
                {
                    break;
                }
            }

            return builder.ToString().Trim();
        }

        public bool TryAddPlayerMessage(
            int senderPlayerIndex,
            string senderDisplayName,
            string rawText,
            out ChatMessageEntry added)
        {
            return TryAddPlayerMessage(
                senderPlayerIndex,
                senderDisplayName,
                rawText,
                timestampUtc: null,
                out added);
        }

        public bool TryAddPlayerMessage(
            int senderPlayerIndex,
            string senderDisplayName,
            string rawText,
            DateTimeOffset? timestampUtc,
            out ChatMessageEntry added)
        {
            added = null;
            string clean = SanitizeMessage(rawText);
            if (string.IsNullOrEmpty(clean))
            {
                return false;
            }

            string cleanName = string.IsNullOrWhiteSpace(senderDisplayName)
                ? $"PLAYER {Math.Max(1, senderPlayerIndex + 1)}"
                : senderDisplayName.Trim();

            added = new ChatMessageEntry(
                senderPlayerIndex,
                cleanName,
                clean,
                timestampUtc ?? DateTimeOffset.UtcNow,
                isSystem: false);
            AppendEntry(added);
            return true;
        }

        public bool TryAddSystemMessage(string rawText, out ChatMessageEntry added)
        {
            return TryAddSystemMessage(rawText, timestampUtc: null, out added);
        }

        public bool TryAddSystemMessage(
            string rawText,
            DateTimeOffset? timestampUtc,
            out ChatMessageEntry added)
        {
            added = null;
            string clean = SanitizeMessage(rawText);
            if (string.IsNullOrEmpty(clean))
            {
                return false;
            }

            added = new ChatMessageEntry(
                -1,
                "SYSTEM",
                clean,
                timestampUtc ?? DateTimeOffset.UtcNow,
                isSystem: true);
            AppendEntry(added);
            return true;
        }

        public void Clear()
        {
            _entries.Clear();
        }

        private void AppendEntry(ChatMessageEntry entry)
        {
            if (_entries.Count >= _maxEntries)
            {
                _entries.RemoveAt(0);
            }

            _entries.Add(entry);
        }
    }
}

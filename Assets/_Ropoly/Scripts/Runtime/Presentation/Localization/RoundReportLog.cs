using System.Collections.Generic;

namespace Ropoly.Presentation.Localization
{
    /// <summary>
    /// Stores reportable gameplay actions for the match log feed below the board status prompt.
    /// Keeps the full match history by default (<c>maxEntries &lt;= 0</c>) or caps at <c>maxEntries</c> if specified.
    /// </summary>
    public sealed class RoundReportLog
    {
        private readonly List<string> _entries = new List<string>();
        private readonly int _maxEntries;

        public RoundReportLog(int maxEntries = 0)
        {
            _maxEntries = maxEntries < 0 ? 0 : maxEntries;
        }

        public IReadOnlyList<string> Entries => _entries;

        public bool AddEntry(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return false;
            }

            string trimmed = message.Trim();
            if (_entries.Count > 0 && _entries[_entries.Count - 1] == trimmed)
            {
                return false;
            }

            _entries.Add(trimmed);
            if (_maxEntries > 0)
            {
                while (_entries.Count > _maxEntries)
                {
                    _entries.RemoveAt(0);
                }
            }

            return true;
        }

        public void Clear()
        {
            _entries.Clear();
        }

        public string FormatReport()
        {
            if (_entries.Count == 0)
            {
                return string.Empty;
            }

            // Show newest events at the top so the most recent turn action is immediately readable.
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (sb.Length > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(_entries[i]);
            }

            return sb.ToString();
        }
    }
}

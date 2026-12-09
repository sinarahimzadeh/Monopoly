using System;
using NUnit.Framework;
using Ropoly.Core.Match;

namespace Ropoly.Tests.EditMode
{
    public sealed class GroupChatHistoryTests
    {
        [Test]
        public void SanitizeMessage_CollapsesWhitespaceAndClampsLength()
        {
            string longInput = "  hello \n\t  world   " + new string('a', 200);
            string sanitized = GroupChatHistory.SanitizeMessage(longInput);

            Assert.That(sanitized.StartsWith("hello world "), Is.True);
            Assert.That(sanitized.Length, Is.EqualTo(GroupChatHistory.MaxMessageLength));
            Assert.That(GroupChatHistory.SanitizeMessage("   \r\n\t  "), Is.Empty);
        }

        [Test]
        public void TryAddMessages_AppendsPlayerAndSystemEntriesWithinCapacity()
        {
            var history = new GroupChatHistory(maxEntries: 3);

            Assert.That(history.TryAddPlayerMessage(0, "  ", "   ", null, out _), Is.False);
            Assert.That(history.TryAddSystemMessage("MATCH STARTED", DateTimeOffset.UtcNow, out ChatMessageEntry sys), Is.True);
            Assert.That(sys.IsSystem, Is.True);

            Assert.That(history.TryAddPlayerMessage(0, "PLAYER 1", "hi everyone", DateTimeOffset.UtcNow, out ChatMessageEntry p1), Is.True);
            Assert.That(p1.SenderPlayerIndex, Is.Zero);
            Assert.That(p1.SenderDisplayName, Is.EqualTo("PLAYER 1"));

            Assert.That(history.TryAddPlayerMessage(1, "PLAYER 2", "good luck", DateTimeOffset.UtcNow, out _), Is.True);
            Assert.That(history.TryAddPlayerMessage(2, "PLAYER 3", "let's trade", DateTimeOffset.UtcNow, out _), Is.True);

            Assert.That(history.Entries, Has.Count.EqualTo(3));
            Assert.That(history.Entries[0].Text, Is.EqualTo("hi everyone"));
            Assert.That(history.Entries[2].Text, Is.EqualTo("let's trade"));
        }
    }
}

using System;
using System.Collections.Generic;
using Nop.Core;

namespace Nop.Plugin.Misc.AIChatbot.Domain
{
    public class ChatSession : BaseEntity
    {
        public Guid CustomerGuid { get; set; }
        public DateTime CreatedOnUtc { get; set; }
        public virtual ICollection<ChatMessage> Messages { get; set; }
    }

    public class ChatMessage : BaseEntity
    {
        public int SessionId { get; set; }
        public string Role { get; set; } // "user" or "model"
        public string Content { get; set; }
        public DateTime CreatedOnUtc { get; set; }
    }
}

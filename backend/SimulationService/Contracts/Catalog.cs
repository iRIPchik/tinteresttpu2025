using System.Text.Json.Nodes;

namespace SimulationService.Contracts;

public static class Catalog
{
    public static readonly Dictionary<string, string> Fields = new()
    {
        ["get_feed_batch"] = "limit",
        ["mark_candidate_viewed"] = "card_ref",
        ["get_view_history"] = "limit cursor?",
        ["search_candidates"] = "limit cursor? q? city? jobTitle? minAge? maxAge? hobbies?",
        ["open_profile"] = "card_ref",
        ["get_reaction_state"] = "card_ref",
        ["set_reaction"] = "card_ref state",
        ["get_conversations"] = "limit cursor?",
        ["get_messages"] = "conversation_ref limit cursor?",
        ["send_message"] = "conversation_ref",
        ["mark_conversation_read"] = "conversation_ref",
        ["get_notifications"] = "limit cursor?",
        ["open_notification_target"] = "notification_ref",
        ["mark_notification_read"] = "notification_ref"
    };
    public static readonly string[] Writes = ["send_message", "set_reaction", "mark_candidate_viewed", "mark_notification_read", "mark_conversation_read"];
    public static bool Valid(ToolIntent intent)
    {
        if (!Fields.TryGetValue(intent.ToolName, out var fields)) return false;
        var names = fields.Split(' ');
        var args = intent.Arguments;
        if (names.Any(k => !k.EndsWith('?') && !args.ContainsKey(k))) return false;
        foreach (var (key, node) in args)
        {
            if (!(names.Contains(key) || names.Contains(key + "?")) || node is not JsonValue v) return false;
            if (key == "limit")
            {
                int max = intent.ToolName is "get_feed_batch" or "search_candidates" or "get_view_history" ? 5 : 100;
                if (!v.TryGetValue<int>(out var n) || n < 1 || n > max) return false;
            }
            else if (key is "minAge" or "maxAge")
            {
                if (!v.TryGetValue<int>(out var age) || age is < 1 or > 120) return false;
            }
            else if (!v.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text) || text.Length > 200 ||
                (key == "state" && text is not ("like" or "dislike" or "none"))) return false;
        }
        return true;
    }
}

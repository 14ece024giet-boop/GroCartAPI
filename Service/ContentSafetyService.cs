using System.Text.RegularExpressions;

namespace GroCartAPI.Service
{
    public interface IContentSafetyService
    {
        (bool IsSafe, string? Reason) ValidateProductContent(string title, string? description, string? brand);
    }

    public class ContentSafetyService : IContentSafetyService
    {
        // Multi-lingual (English, Hindi, Hinglish) and prohibited goods blocklist patterns
        private static readonly string[] ProhibitedKeywords = new[]
        {
            // Profanity & Abusive terms
            "fuck", "shit", "bitch", "bastard", "asshole", "dick", "pussy", "cunt", "nude", "porn", "sex", "xxx",
            "chutiya", "gand", "bhosd", "madarchod", "behenchod", "bhenchod", "lauda", "loda", "harami", "kaminey",
            "choot", "randi", "saala", "kamina",
            // Illegal / Restricted items in grocery apps
            "gun", "pistol", "weapon", "bomb", "explosive", "ammunition", "cocaine", "heroin", "marijuana", "weed", "ganja", "charas", "meth", "drugs", "poison", "cyanide"
        };

        private static readonly Regex SpamRegex = new Regex(@"^[a-z]{8,}$|^(\w)\1{5,}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public (bool IsSafe, string? Reason) ValidateProductContent(string title, string? description, string? brand)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return (false, "Product title cannot be empty.");
            }

            string combinedText = $"{title} {description ?? ""} {brand ?? ""}".ToLowerInvariant();

            // 1. Check prohibited keywords
            foreach (var keyword in ProhibitedKeywords)
            {
                // Word boundary match
                var pattern = $@"\b{Regex.Escape(keyword)}\b";
                if (Regex.IsMatch(combinedText, pattern, RegexOptions.IgnoreCase))
                {
                    return (false, "Product title or description contains inappropriate or restricted words.");
                }
            }

            // 2. Check for gibberish / spam titles (e.g. "asdfghjkl" or "aaaaaaa")
            var titleTrimmed = title.Trim();
            if (titleTrimmed.Length > 8 && !titleTrimmed.Contains(' ') && SpamRegex.IsMatch(titleTrimmed))
            {
                return (false, "Product title appears to be random spam. Please enter a valid grocery product name.");
            }

            return (true, null);
        }
    }
}


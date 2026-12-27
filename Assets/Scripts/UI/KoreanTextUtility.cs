namespace TheLastArk.UI
{
    public static class KoreanTextUtility
    {
        public static bool HasBatchim(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            bool insideTag = false;
            for (int i = text.Length - 1; i >= 0; i--)
            {
                char c = text[i];
                if (c == '>') { insideTag = true; continue; }
                if (c == '<') { insideTag = false; continue; }
                if (insideTag) continue;

                if (c >= '\uAC00' && c <= '\uD7A3')
                    return ((c - '\uAC00') % 28) != 0;

                if (c >= '0' && c <= '9')
                    return c == '0' || c == '1' || c == '3' || c == '6' || c == '7' || c == '8';

                if (char.IsLetter(c))
                {
                    char lower = char.ToLowerInvariant(c);
                    return lower == 'l' || lower == 'm' || lower == 'n' || lower == 'r';
                }
            }

            return false;
        }

        public static string WithParticle(string text, string consonantParticle, string vowelParticle)
            => text + (HasBatchim(text) ? consonantParticle : vowelParticle);

        public static string EunNeun(string text) => WithParticle(text, "은", "는");
        public static string IGa(string text) => WithParticle(text, "이", "가");
        public static string EulReul(string text) => WithParticle(text, "을", "를");
    }
}

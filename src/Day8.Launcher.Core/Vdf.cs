using System.Collections.Generic;
using System.Text;

namespace Day8.Launcher
{
    /// <summary>Minimal reader for Steam's text KeyValues (.vdf/.acf) files.</summary>
    public sealed class VdfNode
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, VdfNode> Children = new Dictionary<string, VdfNode>(System.StringComparer.OrdinalIgnoreCase);

        public VdfNode Child(params string[] path)
        {
            var n = this;
            foreach (var p in path) { if (n == null || !n.Children.TryGetValue(p, out n)) return null; }
            return n;
        }

        public string Get(string key) => Values.TryGetValue(key, out var v) ? v : null;

        public static VdfNode Parse(string text)
        {
            int i = 0;
            var root = new VdfNode();
            ParseInto(root, text, ref i);
            return root;
        }

        private static void ParseInto(VdfNode node, string s, ref int i)
        {
            while (true)
            {
                var key = Token(s, ref i);
                if (key == null || key == "}") return;
                var next = Token(s, ref i);
                if (next == null) return;
                if (next == "{")
                {
                    var child = new VdfNode();
                    ParseInto(child, s, ref i);
                    node.Children[key] = child;
                }
                else node.Values[key] = next;
            }
        }

        private static string Token(string s, ref int i)
        {
            while (i < s.Length)
            {
                if (char.IsWhiteSpace(s[i])) { i++; continue; }
                if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                break;
            }
            if (i >= s.Length) return null;
            if (s[i] == '{' || s[i] == '}') return s[i++].ToString();
            if (s[i] == '"')
            {
                var sb = new StringBuilder(); i++;
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length) { i++; sb.Append(s[i] == 'n' ? '\n' : s[i] == 't' ? '\t' : s[i]); }
                    else sb.Append(s[i]);
                    i++;
                }
                i++;
                return sb.ToString();
            }
            var start = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}') i++;
            return s.Substring(start, i - start);
        }
    }
}

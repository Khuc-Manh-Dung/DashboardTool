using System.Text;

namespace DashboardTool.VietnameseEncoding.Internal;

/// <summary>
/// Single-pass, longest-match-first Trie string replacer.
/// Never performs sequential string.Replace() calls, preventing double-conversion bugs.
/// </summary>
internal sealed class SinglePassReplacer
{
    private sealed class TrieNode
    {
        public Dictionary<char, TrieNode>? Children;
        public string? Replacement;
    }

    private readonly TrieNode _root = new();

    public SinglePassReplacer(IEnumerable<KeyValuePair<string, string>> mappings)
    {
        foreach (var (source, target) in mappings)
        {
            if (string.IsNullOrEmpty(source))
            {
                continue;
            }

            var node = _root;
            foreach (var ch in source)
            {
                node.Children ??= [];
                if (!node.Children.TryGetValue(ch, out var next))
                {
                    next = new TrieNode();
                    node.Children[ch] = next;
                }
                node = next;
            }

            node.Replacement = target;
        }
    }

    public string Replace(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        StringBuilder? sb = null;
        var i = 0;
        var len = input.Length;

        while (i < len)
        {
            var node = _root;
            var matchLen = 0;
            string? matchReplacement = null;
            var j = i;

            while (j < len && node.Children is not null && node.Children.TryGetValue(input[j], out var next))
            {
                node = next;
                j++;
                if (node.Replacement is not null)
                {
                    matchLen = j - i;
                    matchReplacement = node.Replacement;
                }
            }

            if (matchReplacement is not null)
            {
                if (sb is null)
                {
                    sb = new StringBuilder(len);
                    if (i > 0)
                    {
                        sb.Append(input, 0, i);
                    }
                }

                sb.Append(matchReplacement);
                i += matchLen;
            }
            else
            {
                sb?.Append(input[i]);
                i++;
            }
        }

        return sb is null ? input : sb.ToString();
    }
}

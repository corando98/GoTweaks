using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Shared.Enums;
using Windows.Foundation.Collections;

namespace Shared.IPC
{
    /// <summary>
    /// Message format for Named Pipe communication between widget and helper.
    /// Provides JSON serialization/deserialization compatible with ValueSet format.
    /// </summary>
    public class PipeMessage
    {
        /// <summary>
        /// Unique request ID for correlating requests with responses.
        /// Set by client, echoed by server. 0 means async push (no correlation needed).
        /// </summary>
        public int RequestId { get; set; }

        /// <summary>
        /// Command type (Get, Set, Response)
        /// </summary>
        public Command Command { get; set; }

        /// <summary>
        /// Function/property being accessed
        /// </summary>
        public Function Function { get; set; }

        /// <summary>
        /// Content/value (string representation)
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        /// Additional key-value pairs
        /// </summary>
        public Dictionary<string, object> Extra { get; set; } = new Dictionary<string, object>();

        /// <summary>
        /// Creates a PipeMessage from a ValueSet
        /// </summary>
        public static PipeMessage FromValueSet(ValueSet valueSet)
        {
            var msg = new PipeMessage();

            if (valueSet.TryGetValue(nameof(Command), out var cmdObj))
            {
                msg.Command = (Command)(int)cmdObj;
            }

            if (valueSet.TryGetValue(nameof(Function), out var funcObj))
            {
                msg.Function = (Function)(int)funcObj;
            }

            if (valueSet.TryGetValue(nameof(Content), out var contentObj))
            {
                msg.Content = ContentText(contentObj);
            }

            if (valueSet.TryGetValue(nameof(RequestId), out var id))
                msg.RequestId = Convert.ToInt32(id, CultureInfo.InvariantCulture);

            // Copy other properties
            foreach (var kvp in valueSet)
            {
                if (kvp.Key != nameof(RequestId) && kvp.Key != nameof(Command) && kvp.Key != nameof(Function) && kvp.Key != nameof(Content))
                {
                    msg.Extra[kvp.Key] = kvp.Value;
                }
            }

            return msg;
        }

        /// <summary>
        /// Converts to a ValueSet for compatibility with existing code
        /// </summary>
        public ValueSet ToValueSet()
        {
            var valueSet = new ValueSet
            {
                { nameof(Command), (int)Command },
                { nameof(Function), (int)Function }
            };

            if (Content != null)
            {
                valueSet[nameof(Content)] = Content;
            }

            foreach (var kvp in Extra)
            {
                valueSet[kvp.Key] = kvp.Value;
            }

            return valueSet;
        }

        /// <summary>
        /// Serializes to JSON string
        /// </summary>
        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{");
            sb.Append($"\"RequestId\":{RequestId}");
            sb.Append($",\"Command\":{(int)Command}");
            sb.Append($",\"Function\":{(int)Function}");

            if (Content != null)
            {
                sb.Append($",\"Content\":\"{EscapeJson(Content)}\"");
            }

            foreach (var kvp in Extra)
            {
                if (kvp.Key == nameof(RequestId)) continue;
                sb.Append($",\"{EscapeJson(kvp.Key)}\":");
                sb.Append(ValueToJson(kvp.Value));
            }

            sb.Append("}");
            return sb.ToString();
        }

        // Widget requests keep primitive Content unquoted. Helper replies use ToJson.
        public static string ValueSetToJson(ValueSet values, int requestId)
        {
            var sb = new StringBuilder();
            sb.Append($"{{\"RequestId\":{requestId}");
            foreach (var pair in values)
            {
                if (pair.Key == nameof(RequestId)) continue;
                sb.Append($",\"{EscapeJson(pair.Key)}\":");
                sb.Append(ValueToJson(pair.Value));
            }
            return sb.Append("}").ToString();
        }

        public static PipeMessage FromJson(string json)
        {
            return TryParse(json, out var message) ? message : new PipeMessage();
        }

        // The envelope is flat. Nested payloads (including BatchData) are JSON strings.
        // Anchor every member at the previous delimiter so no invalid text can be skipped.
        private const string JsonString = @"""(?>[^""\\\x00-\x1f]+|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*""";
        private const string JsonNumber = @"-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?";
        private const string Space = @"[ \t\r\n]*";
        // The temporary upgrade pipe in older widgets wraps its sole extra in an object.
        private static readonly Regex UpgradeRequest = new Regex(
            @"^\{""RequestId"":0,""Extra"":\{""UpgradeHelper"":(" + JsonString + @")\}\}\z");
        private static readonly Regex Member = new Regex(@"\G" + Space + "(" + JsonString + ")" +
            Space + ":" + Space + "(" + JsonString + "|" + JsonNumber + "|true|false|null)" + Space + "([,}])");

        public static bool TryParse(string json, out PipeMessage message)
        {
            message = null;
            json = json?.Trim(' ', '\t', '\r', '\n');
            if (string.IsNullOrEmpty(json) || json[0] != '{' || json[json.Length - 1] != '}')
                return false;

            var result = new PipeMessage();
            var upgrade = UpgradeRequest.Match(json);
            if (upgrade.Success)
            {
                result.Extra["UpgradeHelper"] = DecodeString(upgrade.Groups[1].Value);
                message = result;
                return true;
            }

            int pos = 1;
            while (pos < json.Length - 1)
            {
                var match = Member.Match(json, pos);
                if (!match.Success) return false;
                string key = DecodeString(match.Groups[1].Value);
                string token = match.Groups[2].Value;
                switch (key)
                {
                    case nameof(RequestId):
                    case nameof(Command):
                    case nameof(Function):
                        if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                            return false;
                        if (key == nameof(RequestId)) result.RequestId = number;
                        else if (key == nameof(Command)) result.Command = (Command)number;
                        else result.Function = (Function)number;
                        break;
                    case nameof(Content):
                        result.Content = token[0] == '"' ? DecodeString(token) :
                            token == "null" ? null : token == "true" ? "True" : token == "false" ? "False" : token;
                        break;
                    default:
                        object value;
                        if (token[0] == '"') value = DecodeString(token);
                        else if (token == "null") value = null;
                        else if (token == "true" || token == "false") value = token == "true";
                        else if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integer))
                            value = integer;
                        else if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double real)
                            && !double.IsInfinity(real))
                            value = real;
                        else return false;
                        result.Extra[key] = value;
                        break;
                }

                pos += match.Length;
                if (match.Groups[3].Value == "}")
                {
                    if (pos != json.Length) return false;
                    message = result;
                    return true;
                }
            }
            return false;
        }

        private static string EscapeJson(string s)
        {
            if (s == null) return "";
            return Regex.Replace(s.Replace("\\", "\\\\")
                    .Replace("\"", "\\\"")
                    .Replace("\n", "\\n")
                    .Replace("\r", "\\r")
                    .Replace("\t", "\\t"), @"[\x00-\x1f]",
                    match => "\\u" + ((int)match.Value[0]).ToString("x4", CultureInfo.InvariantCulture));
        }

        private static string DecodeString(string token)
        {
            string s = token.Substring(1, token.Length - 2);

            // Single-pass scan, not sequential whole-string Replace() calls. Replacing "\\"
            // with "\" before replacing "\t"/"\n"/"\r" lets a freshly-collapsed backslash pair
            // up with an unrelated adjacent letter from the ORIGINAL string and get misread as
            // an escape one step later — e.g. "C:\\temp" (escaped "C:\temp") collapses "\\" ->
            // "\" first, leaving "C:\temp", and the very next step matches that backslash + "t"
            // as "\t" and corrupts it into a real tab ("C:<TAB>emp"). Decode each escape once.
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char next = s[i + 1];
                    switch (next)
                    {
                        case '"': sb.Append('"'); i++; break;
                        case '\\': sb.Append('\\'); i++; break;
                        case 'n': sb.Append('\n'); i++; break;
                        case 'r': sb.Append('\r'); i++; break;
                        case 't': sb.Append('\t'); i++; break;
                        case '/': sb.Append('/'); i++; break;
                        case 'b': sb.Append('\b'); i++; break;
                        case 'f': sb.Append('\f'); i++; break;
                        case 'u':
                            sb.Append((char)int.Parse(s.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 5;
                            break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static string ContentText(object value)
        {
            if (value is double d)
                return double.IsNaN(d) || double.IsInfinity(d) ? null : d.ToString("R", CultureInfo.InvariantCulture);
            if (value is float f)
                return float.IsNaN(f) || float.IsInfinity(f) ? null : f.ToString("R", CultureInfo.InvariantCulture);
            return value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static string ValueToJson(object value)
        {
            if (value == null) return "null";
            if (value is bool b) return b ? "true" : "false";
            if (value is int || value is long || value is double || value is float)
                return ContentText(value) ?? "null";
            return $"\"{EscapeJson(value.ToString())}\"";
        }

        public override string ToString()
        {
            return $"PipeMessage[{Command} {Function}: {Content?.Substring(0, Math.Min(50, Content?.Length ?? 0))}...]";
        }
    }
}

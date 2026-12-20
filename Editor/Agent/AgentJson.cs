using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UniConfig.Editor
{
    /// <summary>Agent HTTP 使用的小型 JSON 读写。只覆盖对象、数组、字符串、数字、布尔和 null。</summary>
    internal static class AgentJson
    {
        public static object Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            Parser parser = new(text);
            object value = parser.ReadValue();
            parser.SkipWhite();
            if (!parser.Ended)
                throw new FormatException("JSON 末尾有多余内容");
            return value;
        }

        public static Dictionary<string, object> ParseObject(string text)
        {
            object value = Parse(text);
            if (value == null)
                return new Dictionary<string, object>();
            if (value is Dictionary<string, object> obj)
                return obj;
            throw new FormatException("请求体必须是 JSON 对象");
        }

        public static string Write(object value)
        {
            StringBuilder sb = new();
            WriteValue(sb, value);
            return sb.ToString();
        }

        public static string GetString(Dictionary<string, object> obj, string key)
        {
            if (obj == null || !obj.TryGetValue(key, out object value) || value == null)
                return null;
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public static bool GetBool(Dictionary<string, object> obj, string key, bool fallback)
        {
            if (obj == null || !obj.TryGetValue(key, out object value) || value == null)
                return fallback;
            if (value is bool flag)
                return flag;
            throw new FormatException(key + " 必须是布尔值");
        }

        public static bool Has(Dictionary<string, object> obj, string key)
        {
            return obj != null && obj.ContainsKey(key);
        }

        public static Dictionary<string, string> GetStringMap(Dictionary<string, object> obj, string key)
        {
            if (obj == null || !obj.TryGetValue(key, out object value) || value == null)
                return new Dictionary<string, string>();
            if (value is not Dictionary<string, object> map)
                throw new FormatException(key + " 必须是对象");

            Dictionary<string, string> result = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in map)
                result[pair.Key] = pair.Value == null
                    ? string.Empty
                    : Convert.ToString(pair.Value, CultureInfo.InvariantCulture);
            return result;
        }

        private static void WriteValue(StringBuilder sb, object value)
        {
            switch (value)
            {
                case null:
                    sb.Append("null");
                    return;
                case string text:
                    WriteString(sb, text);
                    return;
                case bool flag:
                    sb.Append(flag ? "true" : "false");
                    return;
                case int or long or short or byte:
                    sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                    return;
                case float or double or decimal:
                    sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                    return;
                case Dictionary<string, object> obj:
                    sb.Append('{');
                    bool first = true;
                    foreach (KeyValuePair<string, object> pair in obj)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, pair.Key);
                        sb.Append(':');
                        WriteValue(sb, pair.Value);
                    }

                    sb.Append('}');
                    return;
                case System.Collections.IEnumerable list:
                    sb.Append('[');
                    bool firstItem = true;
                    foreach (object item in list)
                    {
                        if (!firstItem) sb.Append(',');
                        firstItem = false;
                        WriteValue(sb, item);
                    }

                    sb.Append(']');
                    return;
                default:
                    WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
                    return;
            }
        }

        private static void WriteString(StringBuilder sb, string text)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(text))
            {
                foreach (char c in text)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 32)
                                sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else
                                sb.Append(c);
                            break;
                    }
                }
            }

            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _index;

            public Parser(string text)
            {
                _text = text;
            }

            public bool Ended => _index >= _text.Length;

            public void SkipWhite()
            {
                while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                    _index++;
            }

            public object ReadValue()
            {
                SkipWhite();
                if (Ended)
                    throw new FormatException("JSON 不完整");
                char c = _text[_index];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't' || c == 'f') return ReadBool();
                if (c == 'n') return ReadNull();
                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject()
            {
                _index++;
                Dictionary<string, object> obj = new(StringComparer.Ordinal);
                SkipWhite();
                if (TryConsume('}'))
                    return obj;
                while (true)
                {
                    SkipWhite();
                    string key = ReadString();
                    SkipWhite();
                    Expect(':');
                    obj[key] = ReadValue();
                    SkipWhite();
                    if (TryConsume('}'))
                        return obj;
                    Expect(',');
                }
            }

            private List<object> ReadArray()
            {
                _index++;
                List<object> list = new();
                SkipWhite();
                if (TryConsume(']'))
                    return list;
                while (true)
                {
                    list.Add(ReadValue());
                    SkipWhite();
                    if (TryConsume(']'))
                        return list;
                    Expect(',');
                }
            }

            private string ReadString()
            {
                Expect('"');
                StringBuilder sb = new();
                while (_index < _text.Length)
                {
                    char c = _text[_index++];
                    if (c == '"')
                        return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }

                    if (_index >= _text.Length)
                        throw new FormatException("JSON 字符串转义不完整");
                    char esc = _text[_index++];
                    switch (esc)
                    {
                        case '"':
                        case '\\':
                        case '/':
                            sb.Append(esc);
                            break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_index + 4 > _text.Length)
                                throw new FormatException("JSON \\u 转义不完整");
                            string hex = _text.Substring(_index, 4);
                            sb.Append((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _index += 4;
                            break;
                        default:
                            throw new FormatException("无效的 JSON 转义");
                    }
                }

                throw new FormatException("JSON 字符串缺少结束引号");
            }

            private object ReadNumber()
            {
                int start = _index;
                if (_text[_index] == '-')
                    _index++;
                while (_index < _text.Length && (char.IsDigit(_text[_index]) || _text[_index] == '.' ||
                                                 _text[_index] == 'e' || _text[_index] == 'E' ||
                                                 _text[_index] == '+' || _text[_index] == '-'))
                    _index++;
                string token = _text.Substring(start, _index - start);
                if (token.IndexOf('.') >= 0 || token.IndexOf('e') >= 0 || token.IndexOf('E') >= 0)
                {
                    if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                        throw new FormatException("无效的 JSON 数字");
                    return number;
                }

                if (!long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integer))
                    throw new FormatException("无效的 JSON 数字");
                if (integer >= int.MinValue && integer <= int.MaxValue)
                    return (int)integer;
                return integer;
            }

            private bool ReadBool()
            {
                if (Match("true")) return true;
                if (Match("false")) return false;
                throw new FormatException("无效的 JSON 布尔值");
            }

            private object ReadNull()
            {
                if (Match("null")) return null;
                throw new FormatException("无效的 JSON null");
            }

            private bool Match(string token)
            {
                if (_index + token.Length > _text.Length)
                    return false;
                if (string.CompareOrdinal(_text, _index, token, 0, token.Length) != 0)
                    return false;
                _index += token.Length;
                return true;
            }

            private bool TryConsume(char c)
            {
                if (_index < _text.Length && _text[_index] == c)
                {
                    _index++;
                    return true;
                }

                return false;
            }

            private void Expect(char c)
            {
                SkipWhite();
                if (_index >= _text.Length || _text[_index] != c)
                    throw new FormatException("JSON 缺少 '" + c + "'");
                _index++;
            }
        }
    }
}

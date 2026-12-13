using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PlanetGauge
{
    /// <summary>
    /// .plgg JSON 입출력. 읽기는 게임의 레벨 파일 처리기(GDMiniJSON)를 그대로 쓰고,
    /// 쓰기만 사람이 읽기 쉬운 2칸 들여쓰기로 직접 출력한다(기존 .plgg와 같은 모양).
    /// 읽기 결과: Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, bool, int, float, null.
    /// GDMiniJSON은 현재 스레드 문화권으로 숫자를 읽는다. 게임이 시작 시 메인 스레드를 en-US로
    /// 고정하므로(ADOStartup) 메인 스레드에서만 호출한다. 잘못된 JSON은 null 또는 예외가 된다.
    /// </summary>
    internal static class PlanetGaugeJson
    {
        /// <summary>올바른 JSON이 아니면 null.</summary>
        internal static object Deserialize(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            return GDMiniJSON.Json.Deserialize(json[0] == '﻿' ? json.Substring(1) : json);
        }

        internal static string Serialize(object value)
        {
            StringBuilder builder = new StringBuilder(1024);
            WriteValue(builder, value, 0);
            builder.Append('\n');
            return builder.ToString();
        }

        private static void WriteValue(StringBuilder builder, object value, int depth)
        {
            if (value == null)
            {
                builder.Append("null");
            }
            else if (value is string || value is Enum)
            {
                WriteString(builder, value.ToString());
            }
            else if (value is bool)
            {
                builder.Append((bool)value ? "true" : "false");
            }
            else if (value is float)
            {
                builder.Append(((float)value).ToString("R", CultureInfo.InvariantCulture));
            }
            else if (value is double)
            {
                builder.Append(((double)value).ToString("R", CultureInfo.InvariantCulture));
            }
            else if (value is IDictionary<string, object>)
            {
                IDictionary<string, object> dict = (IDictionary<string, object>)value;
                List<KeyValuePair<string, object>> pairs = new List<KeyValuePair<string, object>>(dict);
                WriteContainer(builder, '{', '}', pairs.Count, depth, index =>
                {
                    WriteString(builder, pairs[index].Key);
                    builder.Append(": ");
                    WriteValue(builder, pairs[index].Value, depth + 1);
                });
            }
            else if (value is IList)
            {
                IList list = (IList)value;
                WriteContainer(builder, '[', ']', list.Count, depth, index => WriteValue(builder, list[index], depth + 1));
            }
            else
            {
                builder.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        }

        private static void WriteContainer(
            StringBuilder builder,
            char open,
            char close,
            int count,
            int depth,
            Action<int> writeItem)
        {
            builder.Append(open);
            if (count == 0)
            {
                builder.Append(close);
                return;
            }

            for (int index = 0; index < count; index++)
            {
                builder.Append(index == 0 ? "\n" : ",\n");
                builder.Append(' ', (depth + 1) * 2);
                writeItem(index);
            }

            builder.Append('\n');
            builder.Append(' ', depth * 2);
            builder.Append(close);
        }

        private static void WriteString(StringBuilder builder, string value)
        {
            builder.Append('"');
            foreach (char ch in value)
            {
                switch (ch)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (ch < 0x20)
                        {
                            builder.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(ch);
                        }

                        break;
                }
            }

            builder.Append('"');
        }
    }
}

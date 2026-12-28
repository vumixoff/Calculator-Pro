// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace CalculatorApp.Common
{
    /// <summary>
    /// A small parser for functions of x, used by the graphing mode.
    /// Supports + - * / ^, brackets, implicit multiplication (2x), pi, e and the usual functions.
    /// </summary>
    public sealed class MathExpression
    {
        private static readonly Dictionary<string, Func<double, double>> Functions =
            new Dictionary<string, Func<double, double>>
            {
                { "sin", Math.Sin }, { "cos", Math.Cos }, { "tan", Math.Tan }, { "tg", Math.Tan },
                { "ctg", v => 1 / Math.Tan(v) }, { "cot", v => 1 / Math.Tan(v) },
                { "asin", Math.Asin }, { "acos", Math.Acos }, { "atan", Math.Atan },
                { "arcsin", Math.Asin }, { "arccos", Math.Acos }, { "arctg", Math.Atan },
                { "sinh", Math.Sinh }, { "cosh", Math.Cosh }, { "tanh", Math.Tanh },
                { "sqrt", Math.Sqrt }, { "abs", Math.Abs }, { "exp", Math.Exp },
                { "ln", Math.Log }, { "lg", Math.Log10 }, { "log", Math.Log10 },
                { "floor", Math.Floor }, { "ceil", Math.Ceiling }
            };

        private readonly string m_text;
        private int m_position;
        private int m_depth;

        private MathExpression(string text)
        {
            m_text = text;
        }

        /// <summary>Returns null when the text is not a function of x.</summary>
        public static Func<double, double> Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 200)
            {
                return null;
            }

            var normal = text.ToLowerInvariant().Replace(" ", "").Replace(',', '.')
                .Replace('−', '-').Replace('×', '*').Replace('·', '*').Replace('÷', '/')
                .Replace("π", "pi").Replace("√", "sqrt").Replace('х', 'x'); // Cyrillic "х"
            if (normal.StartsWith("y=", StringComparison.Ordinal))
            {
                normal = normal.Substring(2);
            }

            var parser = new MathExpression(normal);
            var result = parser.Sum();
            return parser.m_position == normal.Length ? result : null;
        }

        private char Peek => m_position < m_text.Length ? m_text[m_position] : '\0';

        private bool Take(char expected)
        {
            if (Peek != expected)
            {
                return false;
            }
            m_position++;
            return true;
        }

        private Func<double, double> Sum()
        {
            var left = Product();
            while (left != null && (Peek == '+' || Peek == '-'))
            {
                bool add = m_text[m_position++] == '+';
                var right = Product();
                if (right == null)
                {
                    return null;
                }
                var first = left;
                left = add ? x => first(x) + right(x) : (Func<double, double>)(x => first(x) - right(x));
            }
            return left;
        }

        private Func<double, double> Product()
        {
            var left = Signed();
            while (left != null)
            {
                char next = Peek;
                Func<double, double> right;
                bool divide = next == '/';
                if (next == '*' || next == '/')
                {
                    m_position++;
                    right = Signed();
                }
                else if (next == '(' || char.IsLetterOrDigit(next))
                {
                    right = Power(); // 2x, 3(x+1)
                }
                else
                {
                    break;
                }

                if (right == null)
                {
                    return null;
                }
                var first = left;
                left = divide ? x => first(x) / right(x) : (Func<double, double>)(x => first(x) * right(x));
            }
            return left;
        }

        // A minus binds weaker than a power: -x^2 is -(x^2).
        private Func<double, double> Signed()
        {
            if (++m_depth > 60)
            {
                return null;
            }

            Func<double, double> result;
            if (Take('-'))
            {
                var value = Signed();
                result = value == null ? null : (Func<double, double>)(x => -value(x));
            }
            else
            {
                Take('+');
                result = Power();
            }
            m_depth--;
            return result;
        }

        private Func<double, double> Power()
        {
            var value = Atom();
            if (value == null || !Take('^'))
            {
                return value;
            }

            var exponent = Signed();
            return exponent == null ? null : (Func<double, double>)(x => Math.Pow(value(x), exponent(x)));
        }

        private Func<double, double> Atom()
        {
            if (++m_depth > 60)
            {
                return null;
            }
            var result = AtomCore();
            m_depth--;
            return result;
        }

        private Func<double, double> AtomCore()
        {
            if (Take('('))
            {
                var inner = Sum();
                return Take(')') ? inner : null;
            }

            int start = m_position;
            while (char.IsDigit(Peek) || Peek == '.')
            {
                m_position++;
            }
            if (m_position > start)
            {
                if (!double.TryParse(m_text.Substring(start, m_position - start), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var number))
                {
                    return null;
                }
                return x => number;
            }

            // The longest name wins, otherwise "cosh" would be read as "cos" of "h...".
            string name = null;
            foreach (var candidate in Functions.Keys)
            {
                if ((name == null || candidate.Length > name.Length)
                    && string.CompareOrdinal(m_text, m_position, candidate, 0, candidate.Length) == 0)
                {
                    name = candidate;
                }
            }
            if (name != null)
            {
                m_position += name.Length;
                // sin(x) as well as sin x; in sin(x)^2 the power applies to the sine.
                var argument = Peek == '(' ? Atom() : Power();
                var apply = Functions[name];
                return argument == null ? null : (Func<double, double>)(x => apply(argument(x)));
            }

            if (Take('x'))
            {
                return x => x;
            }
            if (Take('e'))
            {
                return x => Math.E;
            }
            if (Take('p') && Take('i'))
            {
                return x => Math.PI;
            }
            return null;
        }
    }
}

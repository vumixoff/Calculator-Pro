// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Numerics;
using System.Text;

namespace CalculatorApp.Common
{
    /// <summary>An exact, always reduced fraction with a positive denominator.</summary>
    public readonly struct Fraction
    {
        public Fraction(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
            {
                throw new DivideByZeroException();
            }
            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }
            var common = BigInteger.GreatestCommonDivisor(numerator, denominator);
            Numerator = numerator / common;
            Denominator = denominator / common;
        }

        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        public static Fraction operator +(Fraction a, Fraction b) =>
            new Fraction((a.Numerator * b.Denominator) + (b.Numerator * a.Denominator), a.Denominator * b.Denominator);

        public static Fraction operator -(Fraction a) => new Fraction(-a.Numerator, a.Denominator);

        public static Fraction operator -(Fraction a, Fraction b) => a + -b;

        public static Fraction operator *(Fraction a, Fraction b) =>
            new Fraction(a.Numerator * b.Numerator, a.Denominator * b.Denominator);

        public static Fraction operator /(Fraction a, Fraction b) =>
            new Fraction(a.Numerator * b.Denominator, a.Denominator * b.Numerator);

        public override string ToString() =>
            Denominator.IsOne ? Numerator.ToString() : Numerator + "/" + Denominator;

        /// <summary>"2 1/3"; the same as ToString when there is no whole part or no remainder.</summary>
        public string ToMixed()
        {
            var whole = BigInteger.DivRem(BigInteger.Abs(Numerator), Denominator, out var rest);
            if (whole.IsZero || rest.IsZero)
            {
                return ToString();
            }
            return (Numerator.Sign < 0 ? "-" : "") + whole + " " + rest + "/" + Denominator;
        }

        /// <summary>Long division; a repeating part is put in brackets, as taught at school: 0,(3).</summary>
        public string ToDecimal(string separator)
        {
            const int Limit = 40;
            var whole = BigInteger.DivRem(BigInteger.Abs(Numerator), Denominator, out var rest);
            var text = new StringBuilder((Numerator.Sign < 0 ? "-" : "") + whole);
            if (rest.IsZero)
            {
                return text.ToString();
            }

            var digits = new StringBuilder();
            var seen = new System.Collections.Generic.Dictionary<BigInteger, int>();
            while (!rest.IsZero && digits.Length < Limit && !seen.ContainsKey(rest))
            {
                seen[rest] = digits.Length;
                var digit = BigInteger.DivRem(rest * 10, Denominator, out rest);
                digits.Append(digit.ToString());
            }

            if (!rest.IsZero)
            {
                if (seen.TryGetValue(rest, out var start))
                {
                    digits.Insert(start, '(').Append(')');
                }
                else
                {
                    digits.Append('…');
                }
            }
            return text.Append(separator).Append(digits).ToString();
        }
    }

    /// <summary>
    /// Evaluates expressions with fractions: "1 2/3 + 5/6 × (2 − 0,5)^2".
    /// "a/b" written with whole numbers is one fraction, so "1/2 : 3/4" divides two fractions.
    /// </summary>
    public sealed class FractionExpression
    {
        public Fraction Value { get; private set; }
        // The last operation and its operands, to show how the result is found.
        public char Operation { get; private set; }
        public Fraction Left { get; private set; }
        public Fraction Right { get; private set; }

        private const int MaxBits = 2000;
        private readonly string m_text;
        private int m_position;
        private int m_depth;

        private FractionExpression(string text)
        {
            m_text = text;
        }

        /// <summary>Null when the text cannot be read or divides by zero.</summary>
        public static FractionExpression Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 200)
            {
                return null;
            }

            var normal = text.Replace('−', '-').Replace('–', '-').Replace('×', '*').Replace('·', '*')
                .Replace('÷', ':').Replace('\u00A0', ' ').Replace(',', '.').Trim();
            var parser = new FractionExpression(normal);
            try
            {
                var node = parser.Sum();
                parser.Space();
                if (node == null || parser.m_position != normal.Length)
                {
                    return null;
                }
                return node;
            }
            catch (DivideByZeroException)
            {
                return null;
            }
        }

        private static FractionExpression Of(Fraction value) =>
            Math.Max(BigInteger.Abs(value.Numerator).ToByteArray().Length, value.Denominator.ToByteArray().Length) * 8 > MaxBits
                ? null
                : new FractionExpression("") { Value = value };

        private static FractionExpression Join(char operation, FractionExpression left, FractionExpression right)
        {
            var a = left.Value;
            var b = right.Value;
            var result = Of(operation == '+' ? a + b : operation == '-' ? a - b : operation == '*' ? a * b : a / b);
            if (result != null)
            {
                result.Operation = operation;
                result.Left = a;
                result.Right = b;
            }
            return result;
        }

        private void Space()
        {
            while (m_position < m_text.Length && m_text[m_position] == ' ')
            {
                m_position++;
            }
        }

        private char Peek()
        {
            Space();
            return m_position < m_text.Length ? m_text[m_position] : '\0';
        }

        private FractionExpression Sum()
        {
            var left = Product();
            while (left != null && (Peek() == '+' || Peek() == '-'))
            {
                char operation = m_text[m_position++];
                var right = Product();
                left = right == null ? null : Join(operation, left, right);
            }
            return left;
        }

        private FractionExpression Product()
        {
            var left = Signed();
            while (left != null && (Peek() == '*' || Peek() == ':' || Peek() == '/' || Peek() == '('))
            {
                char next = m_text[m_position];
                if (next != '(')
                {
                    m_position++;
                }
                var right = Signed();
                left = right == null ? null : Join(next == ':' || next == '/' ? '/' : '*', left, right);
            }
            return left;
        }

        private FractionExpression Signed()
        {
            if (++m_depth > 50)
            {
                return null;
            }

            FractionExpression result;
            if (Peek() == '-')
            {
                m_position++;
                var value = Signed();
                result = value == null ? null : Of(-value.Value);
            }
            else
            {
                if (Peek() == '+')
                {
                    m_position++;
                }
                result = Power();
            }
            m_depth--;
            return result;
        }

        private FractionExpression Power()
        {
            var value = Atom();
            if (value == null || Peek() != '^')
            {
                return value;
            }
            m_position++;

            bool brackets = Peek() == '(';
            if (brackets)
            {
                m_position++;
            }
            bool negative = Peek() == '-';
            if (negative)
            {
                m_position++;
            }
            Space();
            if (!Digits(out var power) || power > 100 || (brackets && Peek() != ')'))
            {
                return null;
            }
            if (brackets)
            {
                m_position++;
            }

            int exponent = (int)power;
            var number = value.Value;
            if ((BigInteger.Abs(number.Numerator).ToByteArray().Length + number.Denominator.ToByteArray().Length) * 8 * exponent > MaxBits * 4)
            {
                return null;
            }
            var result = new Fraction(BigInteger.Pow(number.Numerator, exponent), BigInteger.Pow(number.Denominator, exponent));
            return Of(negative ? new Fraction(1, 1) / result : result);
        }

        private bool Digits(out BigInteger value)
        {
            int start = m_position;
            value = BigInteger.Zero;
            while (m_position < m_text.Length && m_text[m_position] >= '0' && m_text[m_position] <= '9')
            {
                value = (value * 10) + (m_text[m_position++] - '0');
            }
            return m_position > start && m_position - start <= 60;
        }

        private FractionExpression Atom()
        {
            if (Peek() == '(')
            {
                m_position++;
                var inner = Sum();
                if (inner == null || Peek() != ')')
                {
                    return null;
                }
                m_position++;
                return inner;
            }

            if (!Digits(out var whole))
            {
                return null;
            }

            if (m_position < m_text.Length && m_text[m_position] == '.')
            {
                m_position++;
                int start = m_position;
                if (!Digits(out var part))
                {
                    return null;
                }
                var scale = BigInteger.Pow(10, m_position - start);
                return Of(new Fraction((whole * scale) + part, scale));
            }

            // A mixed number, "1 2/3".
            int afterWhole = m_position;
            Space();
            if (m_position > afterWhole && Literal(out var rest))
            {
                return Of(new Fraction(whole, 1) + rest);
            }

            // A plain fraction, "2/3".
            m_position = afterWhole;
            if (Slash(out var denominator))
            {
                return Of(new Fraction(whole, denominator));
            }
            m_position = afterWhole;
            return Of(new Fraction(whole, 1));
        }

        private bool Literal(out Fraction value)
        {
            value = default;
            int start = m_position;
            if (Digits(out var numerator) && Slash(out var denominator))
            {
                value = new Fraction(numerator, denominator);
                return true;
            }
            m_position = start;
            return false;
        }

        // "/b" right after a whole number. Before a power or a decimal point it is a division instead.
        private bool Slash(out BigInteger denominator)
        {
            denominator = BigInteger.Zero;
            if (Peek() != '/')
            {
                return false;
            }
            m_position++;
            Space();
            if (!Digits(out denominator))
            {
                return false;
            }
            int end = m_position;
            char next = Peek();
            m_position = end;
            return next != '^' && next != '.';
        }
    }
}

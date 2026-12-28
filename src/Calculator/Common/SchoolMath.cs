// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

using CalculatorApp.ViewModel.Common;

namespace CalculatorApp.Common
{
    /// <summary>
    /// One line of an answer. Label and a message are resource keys when they start with "School_",
    /// otherwise they are shown as they are.
    /// </summary>
    public sealed class SchoolRow
    {
        public SchoolRow(string label, string value)
        {
            Label = label;
            Value = value;
        }

        public string Label { get; }
        public string Value { get; }
    }

    public sealed class SchoolTool
    {
        public SchoolTool(string id, string[] fields, string[] examples, Func<string[], List<SchoolRow>> solve)
        {
            Id = id;
            Fields = fields;
            Examples = examples;
            Solve = solve;
        }

        // "School_Tool_" + Id is the name of the task.
        public string Id { get; }
        public string[] Fields { get; }
        public string[] Examples { get; }
        // Null means the input cannot be used.
        public Func<string[], List<SchoolRow>> Solve { get; }
    }

    /// <summary>The school tasks: fractions, algebra, geometry, trigonometry and calculus.</summary>
    public static class SchoolMath
    {
        private const double Limit = 1e12;

        public static readonly SchoolTool[] Fractions =
        {
            new SchoolTool("Expression", new[] { "School_Expression" }, new[] { "1 2/3 + 5/6" }, Expression),
            new SchoolTool("Compare", new[] { "School_First", "School_Second" }, new[] { "3/4", "5/7" }, Compare),
        };

        public static readonly SchoolTool[] Algebra =
        {
            new SchoolTool("Quadratic", new[] { "a", "b", "c" }, new[] { "1", "-5", "6" }, Quadratic),
            new SchoolTool("System", new[] { "a1", "b1", "c1", "a2", "b2", "c2" }, new[] { "2", "3", "8", "1", "-1", "-1" }, LinearSystem),
            new SchoolTool("Gcd", new[] { "School_Integers" }, new[] { "12 18 30" }, Divisors),
            new SchoolTool("Primes", new[] { "School_Integer" }, new[] { "360" }, Primes),
            new SchoolTool("Arithmetic", new[] { "a1", "d", "n" }, new[] { "2", "3", "10" }, Arithmetic),
            new SchoolTool("Geometric", new[] { "b1", "q", "n" }, new[] { "3", "2", "8" }, Geometric),
            new SchoolTool("Statistics", new[] { "School_Numbers" }, new[] { "5 4 3 5 5 4" }, Statistics),
        };

        public static readonly SchoolTool[] Geometry =
        {
            new SchoolTool("Triangle", new[] { "a", "b", "c" }, new[] { "3", "4", "5" }, Triangle),
            new SchoolTool("RightTriangle", new[] { "School_Leg1", "School_Leg2" }, new[] { "3", "4" }, RightTriangle),
            new SchoolTool("Circle", new[] { "School_Radius" }, new[] { "5" }, v => Positive(v, p => Rows(
                Row("School_Circumference", 2 * Math.PI * p[0]), Row("School_Area", Math.PI * p[0] * p[0])))),
            new SchoolTool("Rectangle", new[] { "a", "b" }, new[] { "4", "6" }, v => Positive(v, p => Rows(
                Row("School_Area", p[0] * p[1]), Row("School_Perimeter", 2 * (p[0] + p[1])),
                Row("School_Diagonal", Math.Sqrt((p[0] * p[0]) + (p[1] * p[1])))))),
            new SchoolTool("Trapezoid", new[] { "a", "b", "h" }, new[] { "8", "4", "3" }, v => Positive(v, p => Rows(
                Row("School_Area", (p[0] + p[1]) / 2 * p[2]), Row("School_Midline", (p[0] + p[1]) / 2)))),
            new SchoolTool("Box", new[] { "a", "b", "c" }, new[] { "2", "3", "4" }, v => Positive(v, p => Rows(
                Row("School_Volume", p[0] * p[1] * p[2]), Row("School_Surface", 2 * ((p[0] * p[1]) + (p[1] * p[2]) + (p[0] * p[2]))),
                Row("School_Diagonal", Math.Sqrt((p[0] * p[0]) + (p[1] * p[1]) + (p[2] * p[2])))))),
            new SchoolTool("Cylinder", new[] { "School_Radius", "h" }, new[] { "3", "5" }, v => Positive(v, p => Rows(
                Row("School_Volume", Math.PI * p[0] * p[0] * p[1]), Row("School_Lateral", 2 * Math.PI * p[0] * p[1]),
                Row("School_Surface", 2 * Math.PI * p[0] * (p[0] + p[1]))))),
            new SchoolTool("Cone", new[] { "School_Radius", "h" }, new[] { "3", "4" }, v => Positive(v, p =>
            {
                double slant = Math.Sqrt((p[0] * p[0]) + (p[1] * p[1]));
                return Rows(Row("School_Volume", Math.PI * p[0] * p[0] * p[1] / 3), Row("School_Slant", slant),
                    Row("School_Lateral", Math.PI * p[0] * slant), Row("School_Surface", Math.PI * p[0] * (p[0] + slant)));
            })),
            new SchoolTool("Sphere", new[] { "School_Radius" }, new[] { "5" }, v => Positive(v, p => Rows(
                Row("School_Volume", 4.0 / 3 * Math.PI * Math.Pow(p[0], 3)), Row("School_Surface", 4 * Math.PI * p[0] * p[0])))),
        };

        public static readonly SchoolTool[] Trigonometry =
        {
            new SchoolTool("Degrees", new[] { "School_AngleDegrees" }, new[] { "30" }, v => Angle(v, true)),
            new SchoolTool("Radians", new[] { "School_AngleRadians" }, new[] { "pi/6" }, v => Angle(v, false)),
            new SchoolTool("Arc", new[] { "School_Value" }, new[] { "0,5" }, Inverse),
            new SchoolTool("SinEquation", new[] { "a" }, new[] { "0,5" }, v => Equation(v, "sin")),
            new SchoolTool("CosEquation", new[] { "a" }, new[] { "0,5" }, v => Equation(v, "cos")),
            new SchoolTool("TanEquation", new[] { "a" }, new[] { "1" }, v => Equation(v, "tg")),
        };

        public static readonly SchoolTool[] Calculus =
        {
            new SchoolTool("Derivative", new[] { "f(x)", "x0" }, new[] { "x^2 + 3x", "2" }, Derivative),
            new SchoolTool("Integral", new[] { "f(x)", "a", "b" }, new[] { "x^2", "0", "3" }, Integral),
            new SchoolTool("Roots", new[] { "f(x)", "a", "b" }, new[] { "x^2 - 4", "-10", "10" }, Roots),
            new SchoolTool("Extremes", new[] { "f(x)", "a", "b" }, new[] { "x^3 - 3x", "-2", "3" }, Extremes),
        };

        #region Input and output

        private static SchoolRow Row(string label, string value) => new SchoolRow(label, value);

        private static SchoolRow Row(string label, double value) => new SchoolRow(label, Number(value));

        private static List<SchoolRow> Rows(params SchoolRow[] rows) => rows.ToList();

        public static string Number(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return "—";
            }
            // Ten digits hide the noise of binary arithmetic.
            double shown = Math.Abs(value) < 1e-10 ? 0 : value;
            return shown.ToString("G10", CultureInfo.CurrentCulture);
        }

        private static bool TryNumber(string text, out double value)
        {
            value = 0;
            var s = (text ?? "").Trim().Replace('−', '-');
            bool negative = s.StartsWith("-", StringComparison.Ordinal);
            if (!EverydayMath.TryParse(negative ? s.Substring(1) : s, out value) || value > Limit)
            {
                return false;
            }
            value = negative ? -value : value;
            return true;
        }

        private static bool TryNumbers(string[] texts, out double[] values)
        {
            values = new double[texts.Length];
            for (int i = 0; i < texts.Length; i++)
            {
                if (!TryNumber(texts[i], out values[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static List<SchoolRow> Positive(string[] texts, Func<double[], List<SchoolRow>> solve) =>
            TryNumbers(texts, out var values) && values.All(v => v > 0) ? solve(values) : null;

        // A number that may be written as an expression, such as "pi/6".
        private static bool TryConstant(string text, out double value)
        {
            value = 0;
            var f = MathExpression.Parse(text);
            if (f == null)
            {
                return false;
            }
            value = f(1.25);
            return value == f(-3.5) && !double.IsNaN(value) && Math.Abs(value) <= Limit;
        }

        private static string[] Parts(string text) =>
            (text ?? "").Split(new[] { ' ', ';', '\t', '\u00A0' }, StringSplitOptions.RemoveEmptyEntries);

        #endregion

        #region Fractions

        private static List<SchoolRow> Expression(string[] v)
        {
            var parsed = FractionExpression.Parse(v[0]);
            if (parsed == null)
            {
                return null;
            }

            var result = parsed.Value;
            var separator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
            var rows = Rows(Row("School_Result", result.ToString()));
            if (result.ToMixed() != result.ToString())
            {
                rows.Add(Row("School_Mixed", result.ToMixed()));
            }
            rows.Add(Row("School_Decimal", result.ToDecimal(separator)));
            if (parsed.Operation != '\0')
            {
                rows.Add(Row("School_Solution", Steps(parsed)));
            }
            return rows;
        }

        private static string Term(Fraction value) => value.Numerator.Sign < 0 ? "(" + value + ")" : value.ToString();

        private static string Steps(FractionExpression e)
        {
            var a = e.Left;
            var b = e.Right;
            if (e.Operation == '+' || e.Operation == '-')
            {
                var common = a.Denominator / BigInteger.GreatestCommonDivisor(a.Denominator, b.Denominator) * b.Denominator;
                var first = a.Numerator * (common / a.Denominator);
                var second = b.Numerator * (common / b.Denominator);
                var total = e.Operation == '+' ? first + second : first - second;
                string sign = e.Operation == '+' ? " + " : " − ";
                string over = common.IsOne ? "" : "/" + common;
                string text = Term(a) + sign + Term(b) + " = " + first + over + sign
                    + (second.Sign < 0 ? "(" + second + over + ")" : second + over) + " = " + total + over;
                return total + over == e.Value.ToString() ? text : text + " = " + e.Value;
            }

            var right = b;
            string start = Term(a) + " × " + Term(b);
            if (e.Operation == '/')
            {
                right = new Fraction(b.Denominator, b.Numerator);
                start = Term(a) + " : " + Term(b) + " = " + Term(a) + " × " + Term(right);
            }
            var top = a.Numerator * right.Numerator;
            var bottom = a.Denominator * right.Denominator;
            string product = bottom.IsOne ? top.ToString() : top + "/" + bottom;
            string solution = start + " = " + product;
            return product == e.Value.ToString() ? solution : solution + " = " + e.Value;
        }

        private static List<SchoolRow> Compare(string[] v)
        {
            var first = FractionExpression.Parse(v[0]);
            var second = FractionExpression.Parse(v[1]);
            if (first == null || second == null)
            {
                return null;
            }
            var a = first.Value;
            var b = second.Value;
            var common = a.Denominator / BigInteger.GreatestCommonDivisor(a.Denominator, b.Denominator) * b.Denominator;
            var left = a.Numerator * (common / a.Denominator);
            var right = b.Numerator * (common / b.Denominator);
            string sign = left > right ? " > " : left < right ? " < " : " = ";
            return Rows(Row("School_Result", a + sign + b),
                Row("School_CommonDenominator", common.IsOne ? left + sign + right : left + "/" + common + sign + right + "/" + common));
        }

        #endregion

        #region Algebra

        private static List<SchoolRow> Quadratic(string[] v)
        {
            if (!TryNumbers(v, out var n))
            {
                return null;
            }
            double a = n[0], b = n[1], c = n[2];
            if (a == 0)
            {
                if (b == 0)
                {
                    return Rows(Row("School_Answer", c == 0 ? "School_AnyX" : "School_NoSolutions"));
                }
                return Rows(Row("School_Answer", "x = " + Number(-c / b)));
            }

            double d = (b * b) - (4 * a * c);
            // Rounding noise must not turn a double root into two or none.
            if (Math.Abs(d) <= 1e-12 * Math.Max(b * b, Math.Abs(4 * a * c)))
            {
                d = 0;
            }
            var rows = Rows(Row("D = b² − 4ac", d));
            if (d < 0)
            {
                rows.Add(Row("School_Answer", "School_NoRealRoots"));
            }
            else if (d == 0)
            {
                rows.Add(Row("School_Answer", "x = " + Number(-b / (2 * a))));
            }
            else
            {
                // This form does not lose precision when b is much larger than a and c.
                double q = -0.5 * (b + (b >= 0 ? 1 : -1) * Math.Sqrt(d));
                double x1 = q / a, x2 = c / q;
                rows.Add(Row("x₁", Math.Min(x1, x2)));
                rows.Add(Row("x₂", Math.Max(x1, x2)));
                string exact = Radical(a, b, d);
                if (exact != null)
                {
                    rows.Add(Row("School_Exact", exact));
                }
            }
            rows.Add(Row("School_Vertex", "(" + Number(-b / (2 * a)) + "; " + Number(c - (b * b / (4 * a))) + ")"));
            return rows;
        }

        // x = (p ± q√r) / s for whole coefficients and an irrational root.
        private static string Radical(double a, double b, double d)
        {
            if (a != Math.Floor(a) || b != Math.Floor(b) || d != Math.Floor(d) || d > 1e12 || Math.Abs(b) > 1e6)
            {
                return null;
            }

            long root = (long)d, outside = 1;
            for (long k = 2; k * k <= root; k++)
            {
                while (root % (k * k) == 0)
                {
                    root /= k * k;
                    outside *= k;
                }
            }
            if (root == 1)
            {
                return null; // the roots are fractions and already shown
            }

            long p = -(long)b, s = 2 * (long)a;
            if (s < 0)
            {
                p = -p;
                s = -s;
            }
            long common = (long)BigInteger.GreatestCommonDivisor(BigInteger.GreatestCommonDivisor(p, outside), s);
            p /= common;
            outside /= common;
            s /= common;

            string part = (outside == 1 ? "" : outside.ToString()) + "√" + root;
            string top = p == 0 ? "±" + part : p + " ± " + part;
            return "x = " + (s == 1 ? top : "(" + top + ") / " + s);
        }

        private static List<SchoolRow> LinearSystem(string[] v)
        {
            if (!TryNumbers(v, out var n))
            {
                return null;
            }
            double a1 = n[0], b1 = n[1], c1 = n[2], a2 = n[3], b2 = n[4], c2 = n[5];
            if ((a1 == 0 && b1 == 0) || (a2 == 0 && b2 == 0))
            {
                return null;
            }
            double det = (a1 * b2) - (a2 * b1);
            if (Math.Abs(det) <= 1e-12 * (Math.Abs(a1 * b2) + Math.Abs(a2 * b1)))
            {
                bool same = Math.Abs((a1 * c2) - (a2 * c1)) <= 1e-9 * (Math.Abs(a1 * c2) + Math.Abs(a2 * c1))
                    && Math.Abs((b1 * c2) - (b2 * c1)) <= 1e-9 * (Math.Abs(b1 * c2) + Math.Abs(b2 * c1));
                return Rows(Row("School_Answer", same ? "School_InfiniteSolutions" : "School_NoSolutions"));
            }
            return Rows(Row("x", ((c1 * b2) - (c2 * b1)) / det), Row("y", ((a1 * c2) - (a2 * c1)) / det));
        }

        private static List<SchoolRow> Divisors(string[] v)
        {
            var parts = (v[0] ?? "").Split(new[] { ' ', ';', ',', '\t', '\u00A0' }, StringSplitOptions.RemoveEmptyEntries);
            var numbers = new List<BigInteger>();
            foreach (var part in parts)
            {
                if (part.Length > 18 || !part.All(ch => ch >= '0' && ch <= '9') || BigInteger.Parse(part, CultureInfo.InvariantCulture).IsZero)
                {
                    return null;
                }
                numbers.Add(BigInteger.Parse(part, CultureInfo.InvariantCulture));
            }
            if (numbers.Count < 2 || numbers.Count > 20)
            {
                return null;
            }

            BigInteger gcd = numbers[0], lcm = numbers[0];
            foreach (var number in numbers.Skip(1))
            {
                gcd = BigInteger.GreatestCommonDivisor(gcd, number);
                lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, number) * number;
            }
            return Rows(Row("School_Gcd", gcd.ToString()), Row("School_Lcm", lcm.ToString()));
        }

        private static List<SchoolRow> Primes(string[] v)
        {
            if (!long.TryParse((v[0] ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number < 2 || number > 1000000000000)
            {
                return null;
            }

            var factors = new List<string>();
            long rest = number, count = 1;
            for (long p = 2; rest > 1; p++)
            {
                if (p * p > rest)
                {
                    p = rest;
                }
                int power = 0;
                while (rest % p == 0)
                {
                    rest /= p;
                    power++;
                }
                if (power > 0)
                {
                    factors.Add(power == 1 ? p.ToString() : p + "^" + power);
                    count *= power + 1;
                }
            }
            bool prime = factors.Count == 1 && count == 2;
            return Rows(Row("School_Factors", number + " = " + string.Join(" · ", factors)),
                Row("School_Kind", prime ? "School_Prime" : "School_Composite"),
                Row("School_DivisorCount", count.ToString()));
        }

        private static bool TryProgression(string[] v, out double first, out double step, out int count)
        {
            count = 0;
            step = 0;
            if (!TryNumber(v[0], out first) || !TryNumber(v[1], out step) || !TryNumber(v[2], out var n)
                || n < 1 || n > 100000 || n != Math.Floor(n))
            {
                return false;
            }
            count = (int)n;
            return true;
        }

        private static List<SchoolRow> Arithmetic(string[] v)
        {
            if (!TryProgression(v, out var a, out var d, out var n))
            {
                return null;
            }
            double last = a + (d * (n - 1));
            return Rows(Row("aₙ", last), Row("Sₙ", (a + last) / 2 * n));
        }

        private static List<SchoolRow> Geometric(string[] v)
        {
            if (!TryProgression(v, out var b, out var q, out var n) || b == 0 || q == 0)
            {
                return null;
            }
            double last = b * Math.Pow(q, n - 1);
            double sum = q == 1 ? b * n : b * (Math.Pow(q, n) - 1) / (q - 1);
            var rows = Rows(Row("bₙ", last), Row("Sₙ", sum));
            if (Math.Abs(q) < 1)
            {
                rows.Add(Row("School_InfiniteSum", b / (1 - q)));
            }
            return rows;
        }

        private static List<SchoolRow> Statistics(string[] v)
        {
            var parts = Parts(v[0]);
            if (parts.Length < 1 || parts.Length > 500 || !TryNumbers(parts, out var values))
            {
                return null;
            }

            var sorted = values.OrderBy(x => x).ToArray();
            int count = sorted.Length;
            double median = count % 2 == 1 ? sorted[count / 2] : (sorted[(count / 2) - 1] + sorted[count / 2]) / 2;
            var groups = sorted.GroupBy(x => x).ToList();
            int most = groups.Max(g => g.Count());
            var rows = Rows(Row("School_Count", count.ToString()), Row("School_Sum", sorted.Sum()),
                Row("School_Mean", sorted.Average()), Row("School_Median", median));
            if (most > 1)
            {
                rows.Add(Row("School_Mode", string.Join("; ", groups.Where(g => g.Count() == most).Select(g => Number(g.Key)))));
            }
            rows.Add(Row("School_Min", sorted[0]));
            rows.Add(Row("School_Max", sorted[count - 1]));
            rows.Add(Row("School_Range", sorted[count - 1] - sorted[0]));
            return rows;
        }

        #endregion

        #region Geometry

        private static string Degrees(double radians) => Number(Math.Round(radians * 180 / Math.PI, 6)) + "°";

        private static List<SchoolRow> Triangle(string[] v) => Positive(v, p =>
        {
            double a = p[0], b = p[1], c = p[2];
            if (a + b <= c || a + c <= b || b + c <= a)
            {
                return Rows(Row("School_Answer", "School_NoTriangle"));
            }
            double s = (a + b + c) / 2;
            double area = Math.Sqrt(s * (s - a) * (s - b) * (s - c));
            double alpha = Math.Acos(Math.Max(-1, Math.Min(1, ((b * b) + (c * c) - (a * a)) / (2 * b * c))));
            double beta = Math.Acos(Math.Max(-1, Math.Min(1, ((a * a) + (c * c) - (b * b)) / (2 * a * c))));
            double gamma = Math.PI - alpha - beta;
            double widest = Math.Max(alpha, Math.Max(beta, gamma));
            string kind = Math.Abs(widest - (Math.PI / 2)) < 1e-7 ? "School_Right" : widest > Math.PI / 2 ? "School_Obtuse" : "School_Acute";
            return Rows(Row("School_Area", area), Row("School_Perimeter", 2 * s),
                Row("∠A", Degrees(alpha)), Row("∠B", Degrees(beta)), Row("∠C", Degrees(gamma)),
                Row("School_Kind", kind), Row("School_Inradius", area / s), Row("School_Circumradius", a * b * c / (4 * area)));
        });

        private static List<SchoolRow> RightTriangle(string[] v) => Positive(v, p =>
        {
            double c = Math.Sqrt((p[0] * p[0]) + (p[1] * p[1]));
            return Rows(Row("School_Hypotenuse", c), Row("School_Area", p[0] * p[1] / 2), Row("School_Perimeter", p[0] + p[1] + c),
                Row("∠A", Degrees(Math.Atan2(p[0], p[1]))), Row("∠B", Degrees(Math.Atan2(p[1], p[0]))));
        });

        #endregion

        #region Trigonometry

        // The values school tables give as roots rather than decimals.
        private static readonly Tuple<double, string>[] Table =
        {
            Tuple.Create(0.0, "0"), Tuple.Create(0.5, "1/2"), Tuple.Create(Math.Sqrt(2) / 2, "√2/2"),
            Tuple.Create(Math.Sqrt(3) / 2, "√3/2"), Tuple.Create(1.0, "1"), Tuple.Create(Math.Sqrt(3) / 3, "√3/3"),
            Tuple.Create(Math.Sqrt(3), "√3"),
        };

        private static string Exact(double value)
        {
            var found = Table.FirstOrDefault(t => Math.Abs(Math.Abs(value) - t.Item1) < 1e-9);
            if (found == null)
            {
                return Number(value);
            }
            if (found.Item1 == 0 || found.Item2 == "1" || found.Item2 == "1/2")
            {
                return Number(value);
            }
            return (value < 0 ? "-" : "") + found.Item2 + " ≈ " + Number(value);
        }

        private static List<SchoolRow> Angle(string[] v, bool degrees)
        {
            if (!TryConstant(v[0], out var given) || Math.Abs(given) > 1e9)
            {
                return null;
            }
            double turn = degrees ? given % 360 : (given * 180 / Math.PI) % 360;
            double radians = turn * Math.PI / 180;
            double sin = Math.Sin(radians), cos = Math.Cos(radians);
            var first = degrees
                ? Row("School_InRadians", Number(given * Math.PI / 180) + " (" + Number(given / 180) + "π)")
                : Row("School_InDegrees", Degrees(given));
            return Rows(first, Row("sin", Exact(sin)), Row("cos", Exact(cos)),
                Row("tg", Math.Abs(cos) < 1e-12 ? "—" : Exact(sin / cos)),
                Row("ctg", Math.Abs(sin) < 1e-12 ? "—" : Exact(cos / sin)));
        }

        private static List<SchoolRow> Inverse(string[] v)
        {
            if (!TryConstant(v[0], out var a))
            {
                return null;
            }
            var rows = new List<SchoolRow>();
            if (Math.Abs(a) <= 1)
            {
                rows.Add(Row("arcsin", Degrees(Math.Asin(a))));
                rows.Add(Row("arccos", Degrees(Math.Acos(a))));
            }
            rows.Add(Row("arctg", Degrees(Math.Atan(a))));
            rows.Add(Row("arcctg", Degrees((Math.PI / 2) - Math.Atan(a))));
            return rows;
        }

        private static List<SchoolRow> Equation(string[] v, string function)
        {
            if (!TryConstant(v[0], out var a))
            {
                return null;
            }
            if (function != "tg" && Math.Abs(a) > 1)
            {
                return Rows(Row("School_Answer", "School_NoSolutions"));
            }

            string answer;
            if (function == "tg")
            {
                answer = "x = " + Degrees(Math.Atan(a)) + " + 180°·n";
            }
            else if (function == "sin")
            {
                double x = Math.Asin(a);
                answer = a == 0 ? "x = 180°·n"
                    : Math.Abs(a) == 1 ? "x = " + Degrees(x) + " + 360°·n"
                    : "x = " + Degrees(x) + " + 360°·n;  x = " + Degrees(Math.PI - x) + " + 360°·n";
            }
            else
            {
                double x = Math.Acos(a);
                answer = a == 0 ? "x = 90° + 180°·n"
                    : a == 1 ? "x = 360°·n"
                    : a == -1 ? "x = 180° + 360°·n"
                    : "x = ±" + Degrees(x) + " + 360°·n";
            }
            return Rows(Row("School_Answer", answer), Row("n", "School_AnyInteger"));
        }

        #endregion

        #region Calculus

        private static bool TryFunction(string[] v, out Func<double, double> f, out double a, out double b)
        {
            a = b = 0;
            f = MathExpression.Parse(v[0]);
            return f != null && TryConstant(v[1], out a) && TryConstant(v[2], out b)
                && a < b && Math.Abs(a) <= 1e6 && Math.Abs(b) <= 1e6;
        }

        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        private static List<SchoolRow> Derivative(string[] v)
        {
            var f = MathExpression.Parse(v[0]);
            if (f == null || !TryConstant(v[1], out var x) || Math.Abs(x) > 1e6)
            {
                return null;
            }

            double y = f(x);
            double h = 1e-5 * Math.Max(1, Math.Abs(x));
            double left = (y - f(x - h)) / h;
            double right = (f(x + h) - y) / h;
            double slope = (f(x - (2 * h)) - (8 * f(x - h)) + (8 * f(x + h)) - f(x + (2 * h))) / (12 * h);
            // A corner or a jump has no derivative: the two sides disagree.
            if (!Finite(y) || !Finite(slope) || !Finite(left) || !Finite(right)
                || Math.Abs(left - right) > 1e-2 * Math.Max(1, Math.Abs(slope)))
            {
                return Rows(Row("School_Answer", "School_NoDerivative"));
            }
            slope = Math.Round(slope, 6);
            double shift = Math.Round(y - (slope * x), 6);
            string x1 = slope == 1 ? "x" : slope == -1 ? "-x" : Number(slope) + "x";
            string tangent = slope == 0 ? "y = " + Number(shift)
                : "y = " + x1 + (shift == 0 ? "" : shift < 0 ? " − " + Number(-shift) : " + " + Number(shift));
            return Rows(Row("f(x0)", y), Row("f′(x0)", slope), Row("School_Tangent", tangent));
        }

        private static double Simpson(Func<double, double> f, double a, double b, int parts)
        {
            double h = (b - a) / parts;
            double sum = f(a) + f(b);
            for (int i = 1; i < parts; i++)
            {
                sum += f(a + (i * h)) * (i % 2 == 0 ? 2 : 4);
            }
            return sum * h / 3;
        }

        private static List<SchoolRow> Integral(string[] v)
        {
            if (!TryFunction(v, out var f, out var a, out var b))
            {
                return null;
            }
            double coarse = Simpson(f, a, b, 4000);
            double fine = Simpson(f, a, b, 8000);
            if (!Finite(coarse) || !Finite(fine) || Math.Abs(fine - coarse) > 1e-4 * Math.Max(1, Math.Abs(fine)))
            {
                return Rows(Row("School_Answer", "School_NoIntegral"));
            }
            return Rows(Row("∫ f(x) dx", Math.Round(fine, 6)));
        }

        private static List<SchoolRow> Roots(string[] v)
        {
            if (!TryFunction(v, out var f, out var a, out var b))
            {
                return null;
            }

            const int Samples = 4000;
            double step = (b - a) / Samples;
            var roots = new List<double>();
            var y = new double[Samples + 1];
            for (int i = 0; i <= Samples; i++)
            {
                y[i] = f(a + (i * step));
            }

            void Add(double x)
            {
                if (roots.Count < 21 && roots.All(r => Math.Abs(r - x) > step))
                {
                    roots.Add(x);
                }
            }

            for (int i = 0; i <= Samples; i++)
            {
                double x = a + (i * step);
                if (y[i] == 0)
                {
                    Add(x);
                }
                if (i < Samples && y[i] * y[i + 1] < 0)
                {
                    double low = x, high = x + step, atLow = y[i];
                    for (int k = 0; k < 80; k++)
                    {
                        double middle = (low + high) / 2;
                        double value = f(middle);
                        if (atLow * value <= 0)
                        {
                            high = middle;
                        }
                        else
                        {
                            low = middle;
                            atLow = value;
                        }
                    }
                    // A sign change at a break, as in 1/x, is not a root.
                    if (Math.Abs(f(low)) <= Math.Min(Math.Abs(y[i]), Math.Abs(y[i + 1])))
                    {
                        Add(low);
                    }
                }
                // A root where the graph only touches the axis, as in (x−1)².
                if (i > 0 && i < Samples && Math.Abs(y[i]) < Math.Abs(y[i - 1]) && Math.Abs(y[i]) < Math.Abs(y[i + 1])
                    && y[i - 1] * y[i + 1] > 0)
                {
                    double best = Narrow(t => Math.Abs(f(t)), x - step, x + step);
                    if (Math.Abs(f(best)) < 1e-9)
                    {
                        Add(best);
                    }
                }
            }

            if (roots.Count == 0)
            {
                return Rows(Row("School_Answer", "School_NoRootsFound"));
            }
            if (roots.Count > 20)
            {
                return Rows(Row("School_Answer", "School_TooManyRoots"));
            }
            return roots.OrderBy(r => r).Select((r, i) => Row("x" + (i + 1), Math.Round(r, 6))).ToList();
        }

        // Ternary search for the smallest value on a short interval.
        private static double Narrow(Func<double, double> f, double low, double high)
        {
            for (int k = 0; k < 100; k++)
            {
                double third = (high - low) / 3;
                if (f(low + third) < f(high - third))
                {
                    high -= third;
                }
                else
                {
                    low += third;
                }
            }
            return (low + high) / 2;
        }

        private static List<SchoolRow> Extremes(string[] v)
        {
            if (!TryFunction(v, out var f, out var a, out var b))
            {
                return null;
            }

            const int Samples = 4000;
            double step = (b - a) / Samples;
            double minX = a, maxX = a, min = f(a), max = min;
            for (int i = 0; i <= Samples; i++)
            {
                double x = a + (i * step);
                double y = f(x);
                if (!Finite(y))
                {
                    return Rows(Row("School_Answer", "School_NotContinuous"));
                }
                if (y < min)
                {
                    min = y;
                    minX = x;
                }
                if (y > max)
                {
                    max = y;
                    maxX = x;
                }
            }
            minX = Narrow(f, Math.Max(a, minX - step), Math.Min(b, minX + step));
            maxX = Narrow(t => -f(t), Math.Max(a, maxX - step), Math.Min(b, maxX + step));
            return Rows(Row("School_Min", Number(Math.Round(f(minX), 6)) + "  (x = " + Number(Math.Round(minX, 5)) + ")"),
                Row("School_Max", Number(Math.Round(f(maxX), 6)) + "  (x = " + Number(Math.Round(maxX, 5)) + ")"));
        }

        #endregion
    }
}

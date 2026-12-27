// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Globalization;
using System.Numerics;

namespace CalculatorApp.ViewModel.Common
{
    public readonly struct DateSpan
    {
        public DateSpan(int years, int months, int days)
        {
            Years = years;
            Months = months;
            Days = days;
        }

        public int Years { get; }
        public int Months { get; }
        public int Days { get; }
    }

    public enum BmiCategory
    {
        Underweight,
        Normal,
        Overweight,
        Obese
    }

    /// <summary>
    /// Formulas behind the everyday calculators. Methods expect already validated input.
    /// </summary>
    public static class EverydayMath
    {
        /// <summary>
        /// Parses a finite, non-negative number; accepts both "." and "," as the decimal separator.
        /// </summary>
        public static bool TryParse(string text, out double value) =>
            TryParse(text, CultureInfo.CurrentCulture.NumberFormat, out value);

        public static bool TryParse(string text, NumberFormatInfo format, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string s = text.Replace(" ", "").Replace("\u00A0", "").Replace("\u202F", "");
            // "1,234.5" and "1.234,5": the separator that comes last is the decimal one.
            int comma = s.LastIndexOf(',');
            int dot = s.LastIndexOf('.');
            if (comma >= 0 && dot >= 0)
            {
                s = comma > dot ? s.Replace(".", "") : s.Replace(",", "");
            }
            else
            {
                char separator = comma >= 0 ? ',' : '.';
                int first = s.IndexOf(separator);
                int last = s.LastIndexOf(separator);
                // A separator that repeats ("1,000,000"), or is the culture's group separator
                // before three digits ("1,000" in English), separates thousands.
                if (first > 0 && (first != last
                    || (format.NumberGroupSeparator == separator.ToString() && s.Length - last == 4 && s.TrimStart('0').IndexOf(separator) > 0)))
                {
                    var groups = s.Split(separator);
                    for (int i = 1; i < groups.Length; i++)
                    {
                        if (groups[i].Length != 3)
                        {
                            return false;
                        }
                    }
                    s = string.Concat(groups);
                }
            }
            s = s.Replace(',', '.');

            return double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
                && !double.IsInfinity(value);
        }

        /// <summary>
        /// Calendar difference between two dates, from &lt;= to.
        /// Whole months are counted first (a month-end start is clamped), then the remaining days.
        /// </summary>
        public static DateSpan Difference(DateTime from, DateTime to)
        {
            from = from.Date;
            to = to.Date;
            int months = ((to.Year - from.Year) * 12) + to.Month - from.Month;
            if (from.AddMonths(months) > to)
            {
                months--;
            }
            int days = (to - from.AddMonths(months)).Days;
            return new DateSpan(months / 12, months % 12, days);
        }

        /// <summary>
        /// The first birthday on or after asOf. 29 February falls on 28 February in common years.
        /// </summary>
        public static DateTime NextBirthday(DateTime birth, DateTime asOf)
        {
            int years = asOf.Year - birth.Year;
            DateTime next = birth.Date.AddYears(years);
            return next < asOf.Date ? birth.Date.AddYears(years + 1) : next;
        }

        public static double Bmi(double weightKg, double heightCm)
        {
            double meters = heightCm / 100;
            return weightKg / (meters * meters);
        }

        /// <summary>
        /// Category for any age. Under 19 years the WHO BMI-for-age z-score is used, which depends on sex;
        /// from 19 years the adult thresholds apply.
        /// </summary>
        public static BmiCategory Classify(double bmi, double ageYears, bool female)
        {
            if (ageYears >= 19)
            {
                return Classify(bmi);
            }

            int months = (int)Math.Floor(ageYears * 12);
            double z = BmiZScore(bmi, months, female);
            // WHO uses wider limits for children up to 5 years old.
            double overweight = months <= 60 ? 2 : 1;
            if (z < -2) return BmiCategory.Underweight;
            if (z <= overweight) return BmiCategory.Normal;
            return z <= overweight + 1 ? BmiCategory.Overweight : BmiCategory.Obese;
        }

        public static double BmiZScore(double bmi, int ageMonths, bool female)
        {
            double[] table = female ? BmiReference.Girls : BmiReference.Boys;
            int row = Math.Max(0, Math.Min(ageMonths, (table.Length / 3) - 1)) * 3;
            double l = table[row], m = table[row + 1], s = table[row + 2];
            return (Math.Pow(bmi / m, l) - 1) / (l * s);
        }

        /// <summary>
        /// Reads an unsigned whole number written in the given base (2 to 16).
        /// </summary>
        public static bool TryParseInBase(string text, int radix, out BigInteger value)
        {
            value = BigInteger.Zero;
            string s = (text ?? string.Empty).Replace(" ", "").ToUpperInvariant();
            if (s.Length == 0)
            {
                return false;
            }

            foreach (char c in s)
            {
                int digit = "0123456789ABCDEF".IndexOf(c);
                if (digit < 0 || digit >= radix)
                {
                    return false;
                }
                value = (value * radix) + digit;
            }
            return true;
        }

        public static string ToBase(BigInteger value, int radix)
        {
            string digits = string.Empty;
            do
            {
                digits = "0123456789ABCDEF"[(int)(value % radix)] + digits;
                value /= radix;
            }
            while (value > 0);
            return digits;
        }

        // WHO adult thresholds.
        public static BmiCategory Classify(double bmi)
        {
            if (bmi < 18.5) return BmiCategory.Underweight;
            if (bmi < 25) return BmiCategory.Normal;
            return bmi < 30 ? BmiCategory.Overweight : BmiCategory.Obese;
        }

        public static double AnnuityPayment(double principal, double annualRatePercent, int months)
        {
            double r = annualRatePercent / 1200;
            return r == 0 ? principal / months : principal * r / (1 - Math.Pow(1 + r, -months));
        }

        // Differentiated loan: equal principal parts plus interest on the remaining balance.
        public static double DifferentiatedFirstPayment(double principal, double annualRatePercent, int months) =>
            (principal / months) + (principal * annualRatePercent / 1200);

        public static double DifferentiatedLastPayment(double principal, double annualRatePercent, int months) =>
            (principal / months) * (1 + (annualRatePercent / 1200));

        public static double DifferentiatedInterest(double principal, double annualRatePercent, int months) =>
            principal * annualRatePercent / 1200 * (months + 1) / 2;

        public static double FutureValue(double initial, double monthly, double annualRatePercent, int months)
        {
            double r = annualRatePercent / 1200;
            if (r == 0)
            {
                return initial + (monthly * months);
            }
            double growth = Math.Pow(1 + r, months);
            return (initial * growth) + (monthly * (growth - 1) / r);
        }

        public static double TaxFromNet(double net, double ratePercent) => net * ratePercent / 100;

        public static double TaxFromGross(double gross, double ratePercent) => gross - (gross / (1 + (ratePercent / 100)));
    }
}

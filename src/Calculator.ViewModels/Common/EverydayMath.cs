// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Globalization;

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
        public static bool TryParse(string text, out double value)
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

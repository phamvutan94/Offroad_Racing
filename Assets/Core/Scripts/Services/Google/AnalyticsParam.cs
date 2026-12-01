using System;

namespace Core.Services.Google
{
    public readonly struct AnalyticsParam
    {
        public string Name { get; }

        public object Value { get; }

        // =========================================================

        public AnalyticsParam(
            string name,
            string value)
        {
            Name = name;
            Value = value;
        }

        public AnalyticsParam(
            string name,
            bool value)
        {
            Name = name;
            Value = value;
        }

        public AnalyticsParam(
            string name,
            int value)
        {
            Name = name;
            Value = value;
        }

        public AnalyticsParam(
            string name,
            long value)
        {
            Name = name;
            Value = value;
        }

        public AnalyticsParam(
            string name,
            float value)
        {
            Name = name;
            Value = value;
        }

        public AnalyticsParam(
            string name,
            double value)
        {
            Name = name;
            Value = value;
        }

        public AnalyticsParam(
            string name,
            Enum value)
        {
            Name = name;
            Value = value;
        }
    }
}
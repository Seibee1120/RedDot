using System.Collections.Generic;
using System.Text;

namespace RedDotFramework
{
    public sealed class RedDotValidationResult
    {
        private readonly List<string> _errors = new();
        private readonly List<string> _warnings = new();

        public IReadOnlyList<string> Errors => _errors;

        public IReadOnlyList<string> Warnings => _warnings;

        public bool IsValid => _errors.Count == 0;

        public bool HasWarnings => _warnings.Count > 0;

        public void Add(string error)
        {
            if (!string.IsNullOrEmpty(error))
            {
                _errors.Add(error);
            }
        }

        public void AddWarning(string warning)
        {
            if (!string.IsNullOrEmpty(warning))
            {
                _warnings.Add(warning);
            }
        }

        public override string ToString()
        {
            if (IsValid && !HasWarnings)
            {
                return "Valid";
            }

            var builder = new StringBuilder();
            foreach (var t in _errors)
            {
                builder.AppendLine(t);
            }

            foreach (var t in _warnings)
            {
                builder.AppendLine("Warning: " + t);
            }

            return builder.ToString().TrimEnd();
        }
    }
}

using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class RedDotValidationResult
    {
        private readonly List<string> errors = new List<string>();

        public IReadOnlyList<string> Errors => errors;

        public bool IsValid => errors.Count == 0;

        public void Add(string error)
        {
            if (!string.IsNullOrEmpty(error))
            {
                errors.Add(error);
            }
        }

        public override string ToString()
        {
            return IsValid ? "Valid" : string.Join(System.Environment.NewLine, errors);
        }
    }
}

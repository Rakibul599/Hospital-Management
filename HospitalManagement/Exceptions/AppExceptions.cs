namespace HospitalManagement.Exceptions
{
    /// <summary>
    /// Thrown by the service layer when input fails validation. Returned as HTTP 400.
    /// </summary>
    public class AppValidationException : Exception
    {
        public Dictionary<string, string[]> Errors { get; }

        public AppValidationException(Dictionary<string, string[]> errors)
            : base("One or more validation errors occurred.")
        {
            Errors = errors;
        }

        public AppValidationException(string field, string message)
            : base(message)
        {
            Errors = new Dictionary<string, string[]> { [field] = [message] };
        }
    }

    /// <summary>
    /// Thrown when a requested record does not exist. Returned as HTTP 404.
    /// </summary>
    public class NotFoundException : Exception
    {
        public NotFoundException(string message) : base(message) { }
    }
}

using System;
using System.Linq;

namespace FluentFlyoutWPF.Classes;

public class DiagnosticTestException : Exception
{
    public const string TestMarker = "diagnostic-test";
    public bool IsDiagnosticTest { get; } = true;

    public DiagnosticTestException()
        : base("Diagnostic Test Exception triggered by developer tools (diagnostic-test)")
    {
    }

    public DiagnosticTestException(string message)
        : base(message)
    {
    }

    public DiagnosticTestException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public static bool IsContainedIn(Exception exception)
    {
        if (exception is DiagnosticTestException)
        {
            return true;
        }

        if (exception is AggregateException aggregate)
        {
            return aggregate.Flatten().InnerExceptions.Any(IsContainedIn);
        }

        return exception.InnerException is not null && IsContainedIn(exception.InnerException);
    }
}

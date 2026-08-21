using System;
using System.Linq;

namespace FluentFlyoutWPF.Helpers;

#region Diagnostic Test Exception

public class DiagnosticTestException : Exception
{
    #region Constants & Test Flags

    public const string TestMarker = "diagnostic-test";
    public bool IsDiagnosticTest { get; } = true;

    #endregion

    #region Constructors

    public DiagnosticTestException()
        : base("Diagnostic Test Exception triggered by developer tools (diagnostic-test)")
    {
    }

    public DiagnosticTestException(
        string message)
        : base(message)
    {
    }

    public DiagnosticTestException(
        string message,
        Exception innerException)
        : base(message, innerException)
    {
    }

    #endregion

    #region Exception Hierarchy Inspection

    public static bool IsContainedIn(
        Exception exception)
    {
        if (exception is DiagnosticTestException)
        {
            return true;
        }

        if (exception is AggregateException aggregate)
        {
            return aggregate.Flatten().InnerExceptions.Any(IsContainedIn);
        }

        return exception.InnerException is not null &&
               IsContainedIn(exception.InnerException);
    }

    #endregion
}

#endregion

namespace JdtReportMcp.Jira;

public sealed class JiraLookupException : Exception
{
    public JiraLookupException(string reason, Exception? innerException = null)
        : base(reason, innerException)
    {
    }
}

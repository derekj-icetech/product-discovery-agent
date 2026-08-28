namespace JdtReportMcp.Jira;

public sealed class JiraLookupException : Exception
{
    public JiraLookupException(string reason)
        : base(reason)
    {
    }
}

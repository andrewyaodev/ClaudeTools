using System.Text.RegularExpressions;
using PowerBIAgent.Runtime.Core.Errors;
using PowerBIAgent.Runtime.ProjectModel;
using Xunit;

namespace PowerBIAgent.Tests.Unit;

public class ErrorCatalogTests
{
    [Fact]
    public void AllErrorCodes_FollowPbiDomainNumberFormat()
    {
        var pattern = new Regex(@"^PBI-[A-Z]{3,4}-\d{3}$");
        foreach (var error in ErrorCatalog.All)
        {
            Assert.Matches(pattern, error.Code);
        }
    }

    [Fact]
    public void NoDuplicateErrorCodes()
    {
        var codes = ErrorCatalog.All.Select(e => e.Code).ToList();
        var distinct = codes.Distinct().ToList();
        Assert.Equal(distinct.Count, codes.Count);
    }

    [Fact]
    public void AllErrorsHaveMessageAndRecovery()
    {
        foreach (var error in ErrorCatalog.All)
        {
            Assert.False(string.IsNullOrEmpty(error.MessageTemplate), $"{error.Code} missing message");
            Assert.False(string.IsNullOrEmpty(error.RecoverySuggestion), $"{error.Code} missing recovery");
        }
    }

    [Fact]
    public void GetByCode_ReturnsCorrectDefinition()
    {
        var def = ErrorCatalog.GetByCode("PBI-PROJ-001");
        Assert.NotNull(def);
        Assert.Contains("pbip", def!.MessageTemplate, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AgentException_CarriesErrorCode()
    {
        var ex = new AgentException("PBI-TMDL-002", "Duplicate measure: Revenue");
        Assert.Equal("PBI-TMDL-002", ex.ErrorCode);
        Assert.Equal("Duplicate measure: Revenue", ex.Message);
    }

    [Fact]
    public void CatalogHasAtLeast20Codes()
    {
        Assert.True(ErrorCatalog.All.Count >= 20,
            $"Expected at least 20 error codes, got {ErrorCatalog.All.Count}");
    }
}

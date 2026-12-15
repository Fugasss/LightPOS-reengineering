using LightPOS.Core.Application;
using Xunit;

namespace LightPOS.UnitTests.Application;

public sealed class ResultTests
{
    [Fact]
    public void Success_HasAValueAndNoError()
    {
        var result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Failure_HasAnErrorAndNoValue()
    {
        var result = Result.Failure<int>(new ServiceError(ErrorCode.NotFound, "missing"));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.NotFound, result.Error!.Code);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void NonGenericResults_ReportSuccessOrError()
    {
        Assert.True(Result.Success().IsSuccess);
        Assert.Equal(ErrorCode.Validation, Result.Failure(ErrorCode.Validation, "bad").Error!.Code);
    }
}

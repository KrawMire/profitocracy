using FluentAssertions;
using Profitocracy.Core.Domain.Model.Shared.ValueObjects;

namespace Profitocracy.Core.Tests.Domain.Model.Shared;

public class CurrencyTests
{
    [Fact]
    public void AvailableCurrencies_All_ShouldListNano()
    {
        Currency.AvailableCurrencies.All.Should().ContainKey("XNO");
        Currency.AvailableCurrencies.All["XNO"].Should().Be(Currency.AvailableCurrencies.Xno);
    }

    [Fact]
    public void AvailableCurrencies_All_ShouldBeKeyedByCode()
    {
        foreach (var (code, currency) in Currency.AvailableCurrencies.All)
        {
            currency.Code.Should().Be(code);
        }
    }
}

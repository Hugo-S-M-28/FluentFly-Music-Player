using FluentFlyoutWPF.Pages;
using Xunit;

namespace FluentFlyout.Tests;

public class NavigationPageActivationTests
{
    [Theory]
    [InlineData(typeof(HomePage))]
    [InlineData(typeof(ExternalHomePage))]
    public void HomeNavigationPages_UseViewModelConstructorInjection(Type pageType)
    {
        Assert.Contains(
            pageType.GetConstructors(),
            constructor => constructor.GetParameters().Length == 1 &&
                           constructor.GetParameters()[0].ParameterType.Name.EndsWith(
                               "ViewModel",
                               StringComparison.Ordinal));
    }
}

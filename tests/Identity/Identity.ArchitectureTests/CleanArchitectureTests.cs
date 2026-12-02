using System.Reflection;
using Dawiny.BuildingBlocks.Common;
using FluentAssertions;
using Identity.API.Controllers;
using Identity.Application;
using Identity.Domain.Entities;
using NetArchTest.Rules;
using Xunit;

namespace Identity.ArchitectureTests;

public sealed class CleanArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(User).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Identity.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly ApiAssembly = typeof(AuthController).Assembly;

    private const string ApplicationNamespace = "Identity.Application";
    private const string InfrastructureNamespace = "Identity.Infrastructure";
    private const string ApiNamespace = "Identity.API";

    [Fact]
    public void Domain_Should_Not_Depend_On_Application_Infrastructure_Or_Api()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationNamespace, InfrastructureNamespace, ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Application_Should_Not_Depend_On_Infrastructure_Or_Api()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Infrastructure_Should_Not_Depend_On_Api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Domain_Entities_Should_Inherit_From_BaseEntity()
    {
        var result = Types.InAssembly(DomainAssembly)
            .That()
            .ResideInNamespace("Identity.Domain.Entities")
            .Should()
            .Inherit(typeof(BaseEntity))
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Controllers_Should_End_With_Controller()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace("Identity.API.Controllers")
            .Should()
            .HaveNameEndingWith("Controller")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }
}

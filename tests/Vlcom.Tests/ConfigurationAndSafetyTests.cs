using Microsoft.Extensions.Configuration;
using Vlcom.Core.Configuration;
using Vlcom.Core.Operands;
using Vlcom.Core.Safety;

namespace Vlcom.Tests;

public sealed class ConfigurationAndSafetyTests
{
    private static IConfiguration Build(params (string Key, string Value)[] items) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(items.Select(item => new KeyValuePair<string, string?>(item.Key, item.Value)))
            .Build();

    private static VlcomOptions SimOptions(bool allowWrite = false, bool allowControl = false) =>
        VlcomOptionsReader.Read(Build(
            ("Targets:0:Name", "sim"),
            ("Targets:0:Host", "127.0.0.1"),
            ("Targets:0:UnitId", "3"),
            ("Targets:0:AllowWrite", allowWrite ? "true" : "false"),
            ("Targets:0:AllowControl", allowControl ? "true" : "false")));

    [Fact]
    public void Reader_AppliesDefaults()
    {
        VlcomOptions options = SimOptions();

        TargetOptions target = Assert.Single(options.Targets);
        Assert.Equal("sim", target.Name);
        Assert.Equal("tcp", target.Transport);
        Assert.Equal(20256, target.Port);
        Assert.Equal(3, target.UnitId);
        Assert.Equal(2000, target.TimeoutMs);
        Assert.Equal(2, target.Retries);
        Assert.False(target.AllowWrite);
        Assert.False(target.AllowControl);
    }

    [Fact]
    public void Reader_EmptyConfiguration_GivesNoTargets()
    {
        Assert.Empty(VlcomOptionsReader.Read(Build()).Targets);
    }

    [Fact]
    public void Reader_DuplicateNames_Throw()
    {
        IConfiguration configuration = Build(
            ("Targets:0:Name", "sim"),
            ("Targets:0:Host", "127.0.0.1"),
            ("Targets:1:Name", "SIM"),
            ("Targets:1:Host", "127.0.0.1"));

        var ex = Assert.Throws<VlcomConfigurationException>(() => VlcomOptionsReader.Read(configuration));

        Assert.Equal("CONFIG_INVALID", ex.Code);
    }

    [Theory]
    [InlineData("Port", "70000")]
    [InlineData("UnitId", "256")]
    [InlineData("Retries", "-1")]
    [InlineData("AllowWrite", "maybe")]
    [InlineData("Transport", "usb")]
    public void Reader_InvalidValues_Throw(string key, string value)
    {
        IConfiguration configuration = Build(
            ("Targets:0:Name", "sim"),
            ("Targets:0:Host", "127.0.0.1"),
            ("Targets:0:" + key, value));

        Assert.Throws<VlcomConfigurationException>(() => VlcomOptionsReader.Read(configuration));
    }

    [Fact]
    public void Reader_TcpWithoutHost_Throws()
    {
        IConfiguration configuration = Build(("Targets:0:Name", "sim"));

        Assert.Throws<VlcomConfigurationException>(() => VlcomOptionsReader.Read(configuration));
    }

    [Fact]
    public void Resolver_NamedTarget_UsesConfigurationAndOverrides()
    {
        ResolvedTarget target = TargetResolver.Resolve(SimOptions(allowWrite: true), new TargetSelection(TargetName: "sim", UnitId: 7, TimeoutMs: 500));

        Assert.False(target.IsAdHoc);
        Assert.Equal("127.0.0.1", target.Host);
        Assert.Equal(7, target.UnitId);
        Assert.Equal(TimeSpan.FromMilliseconds(500), target.Timeout);
        Assert.True(target.AllowWrite);
    }

    [Fact]
    public void Resolver_UnknownTarget_ThrowsTargetUnknown()
    {
        var ex = Assert.Throws<VlcomConfigurationException>(
            () => TargetResolver.Resolve(SimOptions(), new TargetSelection(TargetName: "nie-ma")));

        Assert.Equal("TARGET_UNKNOWN", ex.Code);
    }

    [Fact]
    public void Resolver_AdHoc_NeverAllowsWriteOrControl()
    {
        ResolvedTarget target = TargetResolver.Resolve(SimOptions(allowWrite: true, allowControl: true), new TargetSelection(Host: "127.0.0.1"));

        Assert.True(target.IsAdHoc);
        Assert.Equal(20256, target.Port);
        Assert.False(target.AllowWrite);
        Assert.False(target.AllowControl);
    }

    [Fact]
    public void Resolver_NoTargetOrConflictingOptions_Throw()
    {
        VlcomOptions options = SimOptions();

        Assert.Throws<VlcomConfigurationException>(() => TargetResolver.Resolve(options, new TargetSelection()));
        Assert.Throws<VlcomConfigurationException>(() => TargetResolver.Resolve(options, new TargetSelection(TargetName: "sim", Host: "127.0.0.1")));
        Assert.Throws<VlcomConfigurationException>(() => TargetResolver.Resolve(options, new TargetSelection(TargetName: "sim", Port: 1234)));
        Assert.Throws<VlcomConfigurationException>(() => TargetResolver.Resolve(options, new TargetSelection(Host: "127.0.0.1", UnitId: 999)));
    }

    [Fact]
    public void Safety_Read_IsAlwaysAllowed()
    {
        ResolvedTarget target = TargetResolver.Resolve(SimOptions(), new TargetSelection(Host: "127.0.0.1"));

        Assert.True(SafetyPolicy.Evaluate(OperationKind.Read, target, SafetySwitches.None).Allowed);
    }

    [Theory]
    [InlineData(OperationKind.Write)]
    [InlineData(OperationKind.Control)]
    [InlineData(OperationKind.Initialize)]
    public void Safety_AdHocTarget_NeverWrites(OperationKind operation)
    {
        ResolvedTarget target = TargetResolver.Resolve(SimOptions(allowWrite: true, allowControl: true), new TargetSelection(Host: "127.0.0.1"));
        var switches = new SafetySwitches(AllowWrite: true, AllowControl: true, ConfirmInit: "ad-hoc");

        Assert.False(SafetyPolicy.Evaluate(operation, target, switches).Allowed);
    }

    [Fact]
    public void Safety_Write_NeedsFlagAndConfiguration()
    {
        ResolvedTarget locked = TargetResolver.Resolve(SimOptions(), new TargetSelection(TargetName: "sim"));
        ResolvedTarget open = TargetResolver.Resolve(SimOptions(allowWrite: true), new TargetSelection(TargetName: "sim"));
        var allow = new SafetySwitches(AllowWrite: true);

        Assert.False(SafetyPolicy.Evaluate(OperationKind.Write, open, SafetySwitches.None).Allowed);
        Assert.False(SafetyPolicy.Evaluate(OperationKind.Write, locked, allow).Allowed);
        Assert.True(SafetyPolicy.Evaluate(OperationKind.Write, open, allow).Allowed);
    }

    [Fact]
    public void Safety_Control_NeedsBothFlagsAndBothConfigurationSwitches()
    {
        ResolvedTarget writeOnly = TargetResolver.Resolve(SimOptions(allowWrite: true), new TargetSelection(TargetName: "sim"));
        ResolvedTarget full = TargetResolver.Resolve(SimOptions(allowWrite: true, allowControl: true), new TargetSelection(TargetName: "sim"));

        Assert.False(SafetyPolicy.Evaluate(OperationKind.Control, writeOnly, new SafetySwitches(true, true)).Allowed);
        Assert.False(SafetyPolicy.Evaluate(OperationKind.Control, full, new SafetySwitches(AllowWrite: true)).Allowed);
        Assert.True(SafetyPolicy.Evaluate(OperationKind.Control, full, new SafetySwitches(true, true)).Allowed);
    }

    [Fact]
    public void Safety_Initialize_NeedsExactTargetName()
    {
        ResolvedTarget full = TargetResolver.Resolve(SimOptions(allowWrite: true, allowControl: true), new TargetSelection(TargetName: "sim"));

        Assert.False(SafetyPolicy.Evaluate(OperationKind.Initialize, full, new SafetySwitches(true, true)).Allowed);
        Assert.False(SafetyPolicy.Evaluate(OperationKind.Initialize, full, new SafetySwitches(true, true, "SIM")).Allowed);
        Assert.True(SafetyPolicy.Evaluate(OperationKind.Initialize, full, new SafetySwitches(true, true, "sim")).Allowed);
    }

    [Theory]
    [InlineData(OperandSafetyClass.Memory, OperationKind.Write)]
    [InlineData(OperandSafetyClass.System, OperationKind.Control)]
    [InlineData(OperandSafetyClass.Output, OperationKind.Control)]
    public void Safety_ClassifyWrite_MapsClasses(OperandSafetyClass safetyClass, OperationKind expected)
    {
        Assert.Equal(expected, SafetyPolicy.ClassifyWrite(safetyClass));
    }

    [Fact]
    public void Safety_ClassifyWrite_ReadOnlyOperandHasNoWrite()
    {
        Assert.Null(SafetyPolicy.ClassifyWrite(OperandSafetyClass.ReadOnly));
    }
}

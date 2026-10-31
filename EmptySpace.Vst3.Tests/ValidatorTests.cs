using System.Text;
using NPlug.Validator;
using Xunit.Abstractions;

namespace EmptySpace.Vst3.Tests;

/// <summary>
/// Steinberg's VST3 validator — the SDK's own conformance suite, shipped by NPlug.Validator with a
/// native proxy that hands it this assembly's factory — run over the module in process: bus scans,
/// parameter scans, units, state transitions, processing at every block size and sample rate it
/// tries, automation, flushes, silence and the tail. The whole report goes to the test output.
/// </summary>
public class ValidatorTests(ITestOutputHelper output)
{
    [Fact]
    public void The_Steinberg_Validator_Passes()
    {
        var log = new StringWriter(new StringBuilder());
        var errors = new StringWriter(new StringBuilder());

        var passed = AudioPluginValidator.Validate(() => EmptySpaceFactory.Create().Export(), log, errors);

        var report = log.ToString();
        output.WriteLine(report);
        output.WriteLine(errors.ToString());
        Assert.True(passed, "the validator reported failures; see the test output");
        Assert.Contains("0 tests failed", report);
        Assert.Contains("EmptySpace", report);
    }
}

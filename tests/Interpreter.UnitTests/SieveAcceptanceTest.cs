using Lait.Interpreter;
using Lait.TestDoubles;

using Xunit;

namespace Lait.Interpreter.UnitTests;

public class SieveAcceptanceTest
{
    public static TheoryData<int, string> InputsAndExpectedOutput() => new()
    {
        { 11, "2\n3\n5\n7\n11\n" },
        { 30, "2\n3\n5\n7\n11\n13\n17\n19\n23\n29\n" },
        { 50, "2\n3\n5\n7\n11\n13\n17\n19\n23\n29\n31\n37\n41\n43\n47\n" },
    };

    [Theory]
    [MemberData(nameof(InputsAndExpectedOutput))]
    public void SieveFindsPrimesUpToInput(int input, string expectedOutput)
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sieve.lait"));
        FakeEnvironment environment = new(input.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n");

        new LaitInterpreter(environment).Execute(source);

        Assert.Equal(expectedOutput, environment.Output);
    }
}
using Lait.Lexemes;

using Xunit;

namespace Lait.Lexemes.UnitTests;

public class TokenTest
{
    [Theory]
    [MemberData(nameof(GetTokenEqualityData))]
    public void EqualsComparesTypeAndValue(Token first, Token second, bool expected)
    {
        bool actual = first.Equals(second);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(GetTokenHashCodeData))]
    public void EqualTokensHaveEqualHashCodes(Token first, Token second)
    {
        int firstHashCode = first.GetHashCode();
        int secondHashCode = second.GetHashCode();

        Assert.Equal(firstHashCode, secondHashCode);
    }

    [Theory]
    [MemberData(nameof(GetTokenToStringData))]
    public void ToStringFormatsToken(Token token, string expected)
    {
        string actual = token.ToString();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TokenValueReturnsFloat()
    {
        TokenValue tokenValue = new(2.5);

        double actual = tokenValue.ToFloat();

        Assert.Equal(2.5, actual, tolerance: 1e-12);
    }

    [Fact]
    public void ToFloatThrowsForInteger()
    {
        TokenValue tokenValue = new(10);

        Assert.Throws<InvalidOperationException>(() => tokenValue.ToFloat());
    }

    [Theory]
    [MemberData(nameof(GetTokenValueToIntData))]
    public void TokenValueReturnsInteger(TokenValue tokenValue, int expected)
    {
        int actual = tokenValue.ToInt();

        Assert.Equal(expected, actual);
    }

    public static TheoryData<Token, Token, bool> GetTokenEqualityData()
    {
        return new TheoryData<Token, Token, bool>
        {
            {
                new Token(TokenType.Plus),
                new Token(TokenType.Plus),
                true
            },
            {
                new Token(TokenType.Identifier, "value"),
                new Token(TokenType.Identifier, "value"),
                true
            },
            {
                new Token(TokenType.IntLiteral, 10),
                new Token(TokenType.IntLiteral, 10),
                true
            },
            {
                new Token(TokenType.Plus),
                new Token(TokenType.Minus),
                false
            },
            {
                new Token(TokenType.Identifier, "first"),
                new Token(TokenType.Identifier, "second"),
                false
            },
            {
                new Token(TokenType.Identifier, "10"),
                new Token(TokenType.IntLiteral, 10),
                false
            },
            {
                new Token(TokenType.FloatLiteral, 1.5),
                new Token(TokenType.FloatLiteral, 1.5),
                true
            },
            {
                new Token(TokenType.FloatLiteral, 1.0),
                new Token(TokenType.IntLiteral, 1),
                false
            },
        };
    }

    public static TheoryData<Token, Token> GetTokenHashCodeData()
    {
        return new TheoryData<Token, Token>
        {
            {
                new Token(TokenType.Plus),
                new Token(TokenType.Plus)
            },
            {
                new Token(TokenType.Identifier, "value"),
                new Token(TokenType.Identifier, "value")
            },
            {
                new Token(TokenType.IntLiteral, 10),
                new Token(TokenType.IntLiteral, 10)
            },
            {
                new Token(TokenType.FloatLiteral, 0.5),
                new Token(TokenType.FloatLiteral, 0.5)
            },
        };
    }

    public static TheoryData<Token, string> GetTokenToStringData()
    {
        return new TheoryData<Token, string>
        {
            {
                new Token(TokenType.Plus),
                "Plus"
            },
            {
                new Token(TokenType.Identifier, "value"),
                "Identifier (value)"
            },
            {
                new Token(TokenType.IntLiteral, 10),
                "IntLiteral (10)"
            },
            {
                new Token(TokenType.FloatLiteral, 2.5),
                "FloatLiteral (2.5)"
            },
        };
    }

    public static TheoryData<TokenValue, int> GetTokenValueToIntData()
    {
        return new TheoryData<TokenValue, int>
        {
            {
                new TokenValue(0),
                0
            },
            {
                new TokenValue(2147483647),
                2147483647
            },
        };
    }
}
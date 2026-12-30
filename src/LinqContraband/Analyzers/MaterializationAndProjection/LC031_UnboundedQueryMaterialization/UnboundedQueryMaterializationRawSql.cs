using System;
using System.Text;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC031_UnboundedQueryMaterialization;

public sealed partial class UnboundedQueryMaterializationAnalyzer
{
    /// <summary>
    /// <c>FromSql</c>/<c>FromSqlRaw</c>/<c>FromSqlInterpolated</c> over constant SQL that limits rows at the outer level
    /// (<c>LIMIT n</c>, <c>TOP n</c>, <c>FETCH FIRST/NEXT n ROWS</c>). A limit inside parentheses (a subquery or CTE body),
    /// a comment or a quoted literal does not count, and neither does a top-level set operator, where a limit may cover
    /// only one branch.
    /// </summary>
    private static bool IsRowLimitedRawSqlRoot(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod;
        if (method.Name is not ("FromSql" or "FromSqlRaw" or "FromSqlInterpolated") ||
            method.ContainingNamespace?.ToDisplayString() != "Microsoft.EntityFrameworkCore")
        {
            return false;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Name == "sql")
            {
                // Holes become SQL parameters only for a FormattableString; FromSqlRaw($"...") pastes them in.
                var holesAreParameters = argument.Parameter.Type is { Name: "FormattableString" };
                return TryGetConstantSqlText(argument.Value, holesAreParameters, out var sql) && HasOuterRowLimit(sql);
            }
        }

        return false;
    }

    private static bool TryGetConstantSqlText(IOperation value, bool holesAreParameters, out string sql)
    {
        if (value.ConstantValue is { HasValue: true, Value: string constant })
        {
            sql = constant;
            return true;
        }

        sql = string.Empty;
        if (value.UnwrapConversions() is not IInterpolatedStringOperation interpolated)
            return false;

        var builder = new StringBuilder();
        foreach (var part in interpolated.Parts)
        {
            switch (part)
            {
                case IInterpolatedStringTextOperation { Text.ConstantValue: { HasValue: true, Value: string text } }:
                    builder.Append(text);
                    break;
                case IInterpolationOperation when holesAreParameters:
                    // Each hole becomes a SQL parameter.
                    builder.Append(" {0} ");
                    break;
                default:
                    return false;
            }
        }

        sql = builder.ToString();
        return true;
    }

    private enum SqlToken
    {
        End, Invalid, Other, Open, Close, Comma, Semicolon, Number, Decimal, Parameter, Group,
        Plus, Minus, Limit, Offset, For, Top, Percent, With, Ties, Fetch, Direction, Rows, SetOperator
    }

    private static bool HasOuterRowLimit(string sql)
    {
        var i = 0;
        var limited = false;
        while (true)
        {
            var token = ReadOuter(sql, ref i);
            // Only look ahead for TOP and FETCH. Still check the whole tail for set
            // operators and unbalanced text, even after finding a plausible bound.
            var lookahead = i;
            switch (token)
            {
                case SqlToken.End:
                    return limited;
                case SqlToken.Invalid or SqlToken.SetOperator:
                    return false;
                case SqlToken.Semicolon:
                    return limited && ReadOuter(sql, ref i) == SqlToken.End;

                case SqlToken.Limit:
                    if (!ReadLimit(sql, ref i))
                        return false;
                    limited = true;
                    break;

                case SqlToken.Top:
                    if (IsCount(ReadOuter(sql, ref lookahead)) && !IsUnboundedModifier(sql, lookahead))
                        limited = true;
                    break;

                case SqlToken.Fetch:
                    if (ReadOuter(sql, ref lookahead) != SqlToken.Direction)
                        break;
                    var next = ReadOuter(sql, ref lookahead);
                    if (IsCount(next))
                        next = ReadOuter(sql, ref lookahead);
                    if (next == SqlToken.Rows && !IsUnboundedModifier(sql, lookahead))
                        limited = true;
                    break;
            }
        }
    }

    private static bool IsCount(SqlToken token) =>
        token is SqlToken.Number or SqlToken.Decimal or SqlToken.Parameter or SqlToken.Group;

    private static bool IsUnboundedModifier(string sql, int i)
    {
        var token = ReadOuter(sql, ref i);
        return token == SqlToken.Percent || token == SqlToken.With && ReadOuter(sql, ref i) == SqlToken.Ties;
    }

    // SQLite treats a negative count as unlimited. Check the entire expression,
    // including the second operand in LIMIT offset, count, before accepting it.
    private static bool ReadLimit(string sql, ref int i)
    {
        var count = ReadOuter(sql, ref i);
        if (!IsCount(count))
            return false;
        var end = i;
        var tail = ReadOuter(sql, ref i);
        if (tail == SqlToken.Comma)
        {
            count = ReadOuter(sql, ref i);
            if (!IsCount(count))
                return false;
            end = i;
            tail = ReadOuter(sql, ref i);
        }

        // Preserve simple literal bounds like 2+3. Do not evaluate parameters,
        // compound expressions or arithmetic that could overflow.
        if (count == SqlToken.Number && tail is SqlToken.Plus or SqlToken.Minus)
        {
            if (ReadOuter(sql, ref i) != SqlToken.Number ||
                !TryReadInteger(sql, end, out var left) || !TryReadInteger(sql, i, out var right) ||
                (tail == SqlToken.Plus ? left > long.MaxValue - right : left < right))
                return false;
            tail = ReadOuter(sql, ref i);
        }

        if (tail == SqlToken.Semicolon)
            return ReadOuter(sql, ref i) == SqlToken.End;
        return tail is SqlToken.End or SqlToken.Offset or SqlToken.For;
    }

    private static bool TryReadInteger(string sql, int end, out long value)
    {
        var start = end;
        while (start > 0 && sql[start - 1] is >= '0' and <= '9')
            start--;

        value = 0;
        for (var i = start; i < end; i++)
        {
            var digit = sql[i] - '0';
            if (value > (long.MaxValue - digit) / 10)
                return false;
            value = value * 10 + digit;
        }

        return start < end;
    }

    // Return one token per outer group. Only a single number or parameter
    // qualifies as a count. Skip deeper groups iteratively, without recursion.
    private static SqlToken ReadOuter(string sql, ref int i)
    {
        var token = ReadToken(sql, ref i);
        if (token == SqlToken.Close)
            return SqlToken.Invalid;
        if (token != SqlToken.Open)
            return token;

        var depth = 1;
        var singleCount = false;
        var first = true;
        while (depth > 0)
        {
            token = ReadToken(sql, ref i);
            if (token is SqlToken.Invalid or SqlToken.End)
                return SqlToken.Invalid;
            if (token == SqlToken.Close)
            {
                depth--;
                continue;
            }

            singleCount = first && IsCount(token);
            first = false;
            if (token == SqlToken.Open)
                depth++;
        }

        return singleCount ? SqlToken.Group : SqlToken.Other;
    }

    private static SqlToken ReadToken(string sql, ref int i)
    {
        while (i < sql.Length)
        {
            var c = sql[i];

            // -- line comment, or a MySQL # line comment. A SQL Server #Temp table name reads the same, so everything
            // after a # is ignored; a limit written after one does not count.
            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-' || c == '#')
            {
                while (i < sql.Length && sql[i] != '\n')
                    i++;
                continue;
            }

            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*')
            {
                // SQL Server and PostgreSQL nest block comments. MySQL does not, but reading them as nested only
                // hides more text, so a limit in the ambiguous part does not count.
                var commentDepth = 1;
                i += 2;
                while (commentDepth > 0)
                {
                    if (i + 1 >= sql.Length)
                        return SqlToken.Invalid;
                    if (sql[i] == '/' && sql[i + 1] == '*')
                    {
                        commentDepth++;
                        i += 2;
                    }
                    else if (sql[i] == '*' && sql[i + 1] == '/')
                    {
                        commentDepth--;
                        i += 2;
                    }
                    else
                    {
                        i++;
                    }
                }

                continue;
            }

            if (c is '\'' or '"' or '`' or '[')
            {
                var close = c == '[' ? ']' : c;
                i++;
                while (true)
                {
                    if (i >= sql.Length)
                        return SqlToken.Invalid;
                    // MySQL escapes a quote with a backslash. Elsewhere a trailing backslash is literal, and reading it
                    // as an escape can only leave the text unbalanced, so the limit is not trusted.
                    if (sql[i] == '\\' && close != ']')
                    {
                        i += 2;
                        continue;
                    }

                    if (sql[i] == close)
                    {
                        // A doubled quote is an escaped quote inside the literal.
                        if (i + 1 < sql.Length && sql[i + 1] == close)
                        {
                            i += 2;
                            continue;
                        }

                        break;
                    }

                    i++;
                }

                i++;
                return SqlToken.Other;
            }

            if (c == '$' && TryGetDollarQuoteLength(sql, i, out var length))
            {
                var start = i;
                i += length;
                while (i <= sql.Length - length)
                {
                    var candidate = sql.IndexOf('$', i);
                    if (candidate < 0 || candidate > sql.Length - length)
                        return SqlToken.Invalid;
                    i = candidate;
                    if (string.CompareOrdinal(sql, start, sql, i, length) == 0)
                    {
                        i += length;
                        return SqlToken.Other;
                    }
                    i++;
                }
                return SqlToken.Invalid;
            }

            if (c == '{')
            {
                var start = ++i;
                while (i < sql.Length && sql[i] is >= '0' and <= '9')
                    i++;
                if (i == start || i == sql.Length || sql[i] != '}')
                    return SqlToken.Invalid;
                i++;
                return SqlToken.Parameter;
            }

            if (c is '@' or ':' or '$' or '?')
            {
                var start = ++i;
                while (i < sql.Length && IsWordChar(sql[i]))
                    i++;
                return i > start || c == '?' ? SqlToken.Parameter : SqlToken.Other;
            }

            if (c is >= '0' and <= '9')
            {
                do { i++; } while (i < sql.Length && sql[i] is >= '0' and <= '9');
                // Keep a decimal together so TOP 100.0 PERCENT sees its modifier.
                if (i < sql.Length && sql[i] == '.')
                {
                    i++;
                    while (i < sql.Length && sql[i] is >= '0' and <= '9')
                        i++;
                    return SqlToken.Decimal;
                }
                return SqlToken.Number;
            }

            if (IsWordChar(c))
            {
                var start = i++;
                while (i < sql.Length && IsWordChar(sql[i]))
                    i++;
                return Keyword(sql, start, i - start);
            }

            i++;
            if (char.IsWhiteSpace(c))
                continue;

            return c switch
            {
                '(' => SqlToken.Open,
                ')' => SqlToken.Close,
                ',' => SqlToken.Comma,
                ';' => SqlToken.Semicolon,
                '+' => SqlToken.Plus,
                '-' => SqlToken.Minus,
                _ => SqlToken.Other
            };
        }

        return SqlToken.End;
    }

    private static SqlToken Keyword(string sql, int start, int length)
    {
        bool Is(string word) => length == word.Length &&
            string.Compare(sql, start, word, 0, length, StringComparison.OrdinalIgnoreCase) == 0;

        return length switch
        {
            3 when Is("TOP") => SqlToken.Top,
            3 when Is("FOR") => SqlToken.For,
            3 when Is("ROW") => SqlToken.Rows,
            4 when Is("ROWS") => SqlToken.Rows,
            4 when Is("WITH") => SqlToken.With,
            4 when Is("TIES") => SqlToken.Ties,
            4 when Is("NEXT") => SqlToken.Direction,
            5 when Is("FIRST") => SqlToken.Direction,
            5 when Is("FETCH") => SqlToken.Fetch,
            5 when Is("LIMIT") => SqlToken.Limit,
            6 when Is("OFFSET") => SqlToken.Offset,
            7 when Is("PERCENT") => SqlToken.Percent,
            5 when Is("UNION") || Is("MINUS") => SqlToken.SetOperator,
            6 when Is("EXCEPT") => SqlToken.SetOperator,
            9 when Is("INTERSECT") => SqlToken.SetOperator,
            _ => SqlToken.Other
        };
    }

    private static bool TryGetDollarQuoteLength(string sql, int start, out int length)
    {
        length = 0;
        var i = start + 1;
        if (i < sql.Length && char.IsDigit(sql[i]))
            return false; // $1 is a positional parameter.

        while (i < sql.Length && IsWordChar(sql[i]))
            i++;

        if (i >= sql.Length || sql[i] != '$')
            return false;

        length = i - start + 1;
        return true;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
}

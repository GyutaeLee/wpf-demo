using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WpfDemo.StructuredText
{
    public enum StType { Int, Bool }

    public sealed class StSymbol
    {
        internal StSymbol(string name, StType type, bool isInput, int start)
        {
            Name = name;
            Type = type;
            IsInput = isInput;
            Start = start;
        }

        public string Name { get; }
        public StType Type { get; }
        public bool IsInput { get; }
        internal int Start { get; }
    }

    public sealed class StDiagnostic
    {
        internal StDiagnostic(string kind, string message, string source, int start, int length)
        {
            Kind = kind;
            Message = message;
            Start = start;
            Length = length;
            Line = 1;
            var lineStart = 0;
            for (var index = 0; index < start; index++)
            {
                if (source[index] == '\n' || (source[index] == '\r' &&
                    (index + 1 == source.Length || source[index + 1] != '\n')))
                {
                    Line++;
                    lineStart = index + 1;
                }
            }
            Column = start - lineStart + 1;
        }

        public string Kind { get; }
        public string Message { get; }
        public int Start { get; }
        public int Length { get; }
        public int Line { get; }
        public int Column { get; }
    }

    public sealed class StProgram
    {
        private readonly Action<Dictionary<string, int>> _execute;

        internal StProgram(IEnumerable<StSymbol> symbols, Action<Dictionary<string, int>> execute)
        {
            Symbols = Array.AsReadOnly(symbols.ToArray());
            _execute = execute;
        }

        public IReadOnlyList<StSymbol> Symbols { get; }

        public IReadOnlyDictionary<string, int> Evaluate(IReadOnlyDictionary<string, int> inputs)
        {
            var values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var symbol in Symbols)
            {
                var value = 0;
                if (symbol.IsInput && (!inputs.TryGetValue(symbol.Name, out value) ||
                    (symbol.Type == StType.Bool ? value != 0 && value != 1 : value < short.MinValue || value > short.MaxValue)))
                    throw new ArgumentException("입력 값이 없거나 타입 범위를 벗어났습니다. " + symbol.Name, nameof(inputs));
                values.Add(symbol.Name, value);
            }

            _execute(values);
            return Symbols.Where(symbol => !symbol.IsInput)
                .ToDictionary(symbol => symbol.Name, symbol => values[symbol.Name], StringComparer.OrdinalIgnoreCase);
        }
    }

    public sealed class StCompilation
    {
        internal StCompilation(StProgram program, StDiagnostic diagnostic)
        {
            Program = program;
            Diagnostic = diagnostic;
        }

        public StProgram Program { get; }
        public StDiagnostic Diagnostic { get; }
    }

    public static class StCompiler
    {
        private const int MaxSourceLength = 65536;
        private const int MaxNesting = 64;

        public static StCompilation Compile(string source)
        {
            source = source ?? "";
            if (source.Length > MaxSourceLength)
                return new StCompilation(null, new StDiagnostic("구문", "소스는 최대 65,536자까지 지원합니다.", source, 0, 0));

            try { return new StCompilation(new Parser(source).Parse(), null); }
            catch (CompileException error) { return new StCompilation(null, error.Diagnostic); }
        }

        private sealed class CompileException : Exception
        {
            public CompileException(StDiagnostic diagnostic) { Diagnostic = diagnostic; }
            public StDiagnostic Diagnostic { get; }
        }

        private sealed class Expression
        {
            public Expression(StType type, Func<Dictionary<string, int>, int> read)
            {
                Type = type;
                Read = read;
            }

            public StType Type { get; }
            public Func<Dictionary<string, int>, int> Read { get; }
        }

        private sealed class Parser
        {
            private static readonly Regex Tokens = new Regex(
                @"\G(?:(?<skip>\s+|\(\*[\s\S]*?\*\)|//[^\r\n]*)|[A-Za-z_][A-Za-z_0-9]*|-?[0-9]+|:=|<=|>=|<>|[\s\S])");
            private static readonly Regex Identifier = new Regex(@"^[A-Za-z_][A-Za-z_0-9]*$");
            private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "FUNCTION_BLOCK", "END_FUNCTION_BLOCK", "VAR_INPUT", "VAR_OUTPUT", "END_VAR",
                "INT", "BOOL", "IF", "THEN", "ELSE", "END_IF", "TRUE", "FALSE", "AND", "OR", "NOT"
            };

            private readonly string _source;
            private readonly Dictionary<string, StSymbol> _symbols =
                new Dictionary<string, StSymbol>(StringComparer.OrdinalIgnoreCase);
            private readonly List<StSymbol> _declarations = new List<StSymbol>();
            private int _nextOffset;
            private int _offset;
            private string _token;

            public Parser(string source)
            {
                _source = source;
                Advance();
            }

            public StProgram Parse()
            {
                Expect("FUNCTION_BLOCK");
                ReadIdentifier();
                if (Accept("VAR_INPUT")) ReadDeclarations(isInput: true);
                Expect("VAR_OUTPUT");
                ReadDeclarations(isInput: false);
                var execute = ReadStatements(0);
                Expect("END_FUNCTION_BLOCK");
                if (_token.Length != 0) throw Error("구문", "함수 블록 뒤에는 다른 구문을 둘 수 없습니다.");
                return new StProgram(_declarations, execute);
            }

            private void ReadDeclarations(bool isInput)
            {
                do
                {
                    var offset = _offset;
                    var name = ReadIdentifier();
                    Expect(":");
                    StType type;
                    if (Accept("INT")) type = StType.Int;
                    else if (Accept("BOOL")) type = StType.Bool;
                    else throw Error("타입", "변수 타입은 INT와 BOOL을 지원합니다.");
                    Expect(";");
                    if (_symbols.ContainsKey(name))
                        throw Error("참조", "이미 선언된 변수입니다. " + name, offset, name.Length);
                    var symbol = new StSymbol(name, type, isInput, offset);
                    _symbols.Add(name, symbol);
                    _declarations.Add(symbol);
                } while (!Accept("END_VAR"));
            }

            private Action<Dictionary<string, int>> ReadStatements(int depth)
            {
                CheckNesting(depth);
                var statements = new List<Action<Dictionary<string, int>>>();
                while (_token.Length != 0 && !Is("ELSE") && !Is("END_IF") && !Is("END_FUNCTION_BLOCK"))
                    statements.Add(ReadStatement(depth));

                return values =>
                {
                    foreach (var statement in statements) statement(values);
                };
            }

            private Action<Dictionary<string, int>> ReadStatement(int depth)
            {
                if (Accept("IF"))
                {
                    var conditionOffset = _offset;
                    var conditionLength = _token.Length;
                    var condition = ReadOr(0);
                    if (condition.Type != StType.Bool)
                        throw Error("타입", "IF 조건은 BOOL이어야 합니다.", conditionOffset, conditionLength);
                    Expect("THEN");
                    var whenTrue = ReadStatements(depth + 1);
                    var whenFalse = Accept("ELSE") ? ReadStatements(depth + 1) : null;
                    Expect("END_IF");
                    Expect(";");
                    return values =>
                    {
                        if (condition.Read(values) != 0) whenTrue(values);
                        else whenFalse?.Invoke(values);
                    };
                }

                var offset = _offset;
                var symbol = ReadSymbol();
                if (symbol.IsInput)
                    throw Error("참조", "입력 변수에는 대입할 수 없습니다. " + symbol.Name, offset, symbol.Name.Length);
                Expect(":=");
                var expressionOffset = _offset;
                var expressionLength = _token.Length;
                var expression = ReadOr(0);
                if (expression.Type != symbol.Type)
                    throw Error("타입", $"{symbol.Name}에는 {TypeLabel(symbol.Type)} 값을 대입해야 합니다.",
                        expressionOffset, expressionLength);
                Expect(";");
                return values => values[symbol.Name] = expression.Read(values);
            }

            private Expression ReadOr(int depth) => ReadLogical(() => ReadAnd(depth), "OR", false);

            private Expression ReadAnd(int depth) => ReadLogical(() => ReadEquality(depth), "AND", true);

            private Expression ReadLogical(Func<Expression> readOperand, string op, bool isAnd)
            {
                var first = readOperand();
                if (!Is(op)) return first;
                var operands = new List<Expression> { first };
                while (Is(op))
                {
                    var offset = _offset;
                    Advance();
                    var operand = readOperand();
                    if (first.Type != StType.Bool || operand.Type != StType.Bool)
                        throw Error("타입", $"{op}의 양쪽에는 BOOL이 필요합니다.", offset, op.Length);
                    operands.Add(operand);
                }

                return new Expression(StType.Bool, values =>
                {
                    foreach (var operand in operands)
                    {
                        if ((operand.Read(values) != 0) != isAnd) return isAnd ? 0 : 1;
                    }
                    return isAnd ? 1 : 0;
                });
            }

            private Expression ReadEquality(int depth)
            {
                var left = ReadOrdering(depth);
                return Is("=") || Is("<>") ? ReadComparison(left, () => ReadOrdering(depth)) : left;
            }

            private Expression ReadOrdering(int depth)
            {
                var left = ReadUnary(depth);
                return Is("<") || Is(">") || Is("<=") || Is(">=")
                    ? ReadComparison(left, () => ReadUnary(depth)) : left;
            }

            private Expression ReadComparison(Expression left, Func<Expression> readRight)
            {
                var op = _token;
                var compare = Comparison(op);
                var offset = _offset;
                Advance();
                var right = readRight();
                if (left.Type != right.Type || (left.Type == StType.Bool && op != "=" && op != "<>"))
                    throw Error("타입", $"'{op}'에 {TypeLabel(left.Type)}와 {TypeLabel(right.Type)} 값을 사용할 수 없습니다.",
                        offset, op.Length);
                return new Expression(StType.Bool, values => compare(left.Read(values), right.Read(values)) ? 1 : 0);
            }

            private static Func<int, int, bool> Comparison(string op)
            {
                switch (op)
                {
                    case "=": return (left, right) => left == right;
                    case "<>": return (left, right) => left != right;
                    case "<": return (left, right) => left < right;
                    case ">": return (left, right) => left > right;
                    case "<=": return (left, right) => left <= right;
                    case ">=": return (left, right) => left >= right;
                    default: throw new InvalidOperationException("Unknown comparison operator.");
                }
            }

            private Expression ReadUnary(int depth)
            {
                CheckNesting(depth);
                if (Accept("NOT"))
                {
                    var offset = _offset;
                    var length = _token.Length;
                    var operand = ReadUnary(depth + 1);
                    if (operand.Type != StType.Bool)
                        throw Error("타입", "NOT 뒤에는 BOOL이 필요합니다.", offset, length);
                    return new Expression(StType.Bool, values => operand.Read(values) == 0 ? 1 : 0);
                }

                if (Accept("("))
                {
                    var expression = ReadOr(depth + 1);
                    Expect(")");
                    return expression;
                }

                if (Accept("TRUE")) return new Expression(StType.Bool, values => 1);
                if (Accept("FALSE")) return new Expression(StType.Bool, values => 0);
                if (_token.Length != 0 && (_token[0] == '-' || _token[0] >= '0' && _token[0] <= '9'))
                {
                    if (!short.TryParse(_token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
                        throw Error("타입", "INT 상수는 -32768부터 32767까지 지원합니다.");
                    Advance();
                    return new Expression(StType.Int, values => value);
                }

                var symbol = ReadSymbol();
                return new Expression(symbol.Type, values => values[symbol.Name]);
            }

            private StSymbol ReadSymbol()
            {
                var offset = _offset;
                var name = ReadIdentifier();
                if (!_symbols.TryGetValue(name, out var symbol))
                    throw Error("참조", "선언되지 않은 변수입니다. " + name, offset, name.Length);
                return symbol;
            }

            private string ReadIdentifier()
            {
                var name = _token;
                if (!Identifier.IsMatch(name) || Reserved.Contains(name))
                    throw Error("구문", "변수 또는 함수 블록 이름이 필요합니다.");
                Advance();
                return name;
            }

            private void CheckNesting(int depth)
            {
                if (depth >= MaxNesting) throw Error("구문", "조건문 또는 식의 중첩이 너무 깊습니다.");
            }

            private void Expect(string token)
            {
                if (!Accept(token)) throw Error("구문", $"'{token}'이 필요합니다.");
            }

            private bool Is(string token) => string.Equals(_token, token, StringComparison.OrdinalIgnoreCase);

            private bool Accept(string token)
            {
                if (!Is(token)) return false;
                Advance();
                return true;
            }

            private void Advance()
            {
                while (_nextOffset < _source.Length)
                {
                    var match = Tokens.Match(_source, _nextOffset);
                    _offset = _nextOffset;
                    _nextOffset += match.Length;
                    if (match.Groups["skip"].Success) continue;
                    _token = match.Value;
                    return;
                }

                _offset = _source.Length;
                _token = "";
            }

            private CompileException Error(string kind, string message) => Error(kind, message, _offset, _token.Length);

            private CompileException Error(string kind, string message, int offset, int length) =>
                new CompileException(new StDiagnostic(kind, message, _source, offset, length));
        }

        internal static string TypeLabel(StType type) => type == StType.Bool ? "BOOL" : "INT";
    }
}

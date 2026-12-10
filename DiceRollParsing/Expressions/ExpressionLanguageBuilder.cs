using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Grammars;
using DiceRoll.Parsing.Languages;
using static DiceRoll.Parsing.Grammars.Pattern;

namespace DiceRoll.Parsing.Expressions
{
    /// <summary>
    /// Язык выражений поверх базового <see cref="LanguageBuilder"/>: грамматическое дерево строится в узлы ядра
    /// целиком, правило за правилом. Добавляет то, что нужно только выражениям: обработчики правил, типы узлов как
    /// группы грамматики, операторы одной строкой, перегрузки, приоритеты уровнями, ассоциативность и приведения.
    /// <para>
    /// Типы аргументов оператора берутся из параметров его обработчика (<c>INumeric</c> → группа, объявленная
    /// через <see cref="Type{TNode}"/>), а группы результата — из типа, который он возвращает (вместе с объявленными
    /// приведениями). Повторное объявление оператора с тем же именем, но другими типами аргументов, становится
    /// перегрузкой: <c>equal&lt;int&gt;</c>, <c>equal&lt;bool&gt;</c> и группа <c>equal</c> над ними; при совпадении
    /// текста предпочитается объявленная раньше.
    /// </para>
    /// </summary>
    public sealed class ExpressionLanguageBuilder
    {
        private readonly LanguageBuilder _language;
        private readonly HandlersTableBuilder _handlers;
        private readonly List<TypeDeclaration> _types;
        private readonly List<NodeTypeName> _typeNames;
        private readonly List<OperatorDeclaration> _operators;
        private readonly List<BracketsDeclaration> _brackets;
        private readonly List<string> _operands;

        public ExpressionLanguageBuilder() : this(new LanguageBuilder(), new HandlersTableBuilder(),
            new List<TypeDeclaration>(), new List<NodeTypeName>(), new List<OperatorDeclaration>(),
            new List<BracketsDeclaration>(), new List<string>()) { }

        private ExpressionLanguageBuilder(LanguageBuilder language, HandlersTableBuilder handlers,
            List<TypeDeclaration> types, List<NodeTypeName> typeNames, List<OperatorDeclaration> operators,
            List<BracketsDeclaration> brackets, List<string> operands)
        {
            _language = language;
            _handlers = handlers;
            _types = types;
            _typeNames = typeNames;
            _operators = operators;
            _brackets = brackets;
            _operands = operands;
        }

        /// <summary>Независимая копия всех объявлений (объявления неизменяемы, копируются только списки).</summary>
        internal ExpressionLanguageBuilder Clone() =>
            new(_language.Clone(), _handlers.Clone(), new List<TypeDeclaration>(_types),
                new List<NodeTypeName>(_typeNames), new List<OperatorDeclaration>(_operators),
                new List<BracketsDeclaration>(_brackets), new List<string>(_operands));

        // types and names

        /// <summary>
        /// Тип узлов <typeparamref name="TNode"/> как группа <paramref name="group"/>: туда попадают все операторы,
        /// которые его возвращают, и из неё берутся аргументы такого типа. Имя типа не передаётся правилам группы.
        /// </summary>
        public ExpressionLanguageBuilder Type<TNode>(string group, string name = null) where TNode : INode
        {
            ArgumentException.ThrowIfNullOrEmpty(group);

            if (_types.Any(x => x.Clr == typeof(TNode) || x.Group == group))
                throw new ArgumentException($"Type {typeof(TNode).Name} or group '{group}' is already declared.");

            _types.Add(new TypeDeclaration(typeof(TNode), group));
            _language.Group(group);
            _language.Name(group, name ?? group, inherit: false);
            _typeNames.Add(new NodeTypeName(typeof(TNode), name ?? group));

            return this;
        }

        /// <inheritdoc cref="LanguageBuilder.Name"/>
        public ExpressionLanguageBuilder Name(string ruleOrGroup, string readableName, bool inherit = true) =>
            With(x => x.Name(ruleOrGroup, readableName, inherit));

        /// <summary>Читаемое имя типа узлов, у которого нет своей группы (например, результата сравнения).</summary>
        public ExpressionLanguageBuilder Name<TNode>(string readableName) where TNode : INode
        {
            ArgumentException.ThrowIfNullOrEmpty(readableName);

            _typeNames.Add(new NodeTypeName(typeof(TNode), readableName));
            return this;
        }

        // operands

        /// <summary>Лист: <paramref name="parse"/> получает весь распознанный текст.</summary>
        public ExpressionLanguageBuilder Operand<TResult>(string rule, Pattern pattern, Func<Substring, TResult> parse,
            string name = null, string[] into = null) where TResult : INode =>
            Declare(rule, Array.Empty<Type>(), typeof(TResult), _ => pattern,
                parse is null ? null : Handler.Operand(x => parse(x)), name, into).AsOperand(rule);

        /// <summary>
        /// Правило читается как одно значение, хотя собрано из частей и обработчиком: «2d6» — операнд, а не
        /// «2», «d» и «6». Операнды из <see cref="Operand{TResult}"/> отмечены и так.
        /// </summary>
        public ExpressionLanguageBuilder AsOperand(string rule)
        {
            ArgumentException.ThrowIfNullOrEmpty(rule);

            if (!_operands.Contains(rule))
                _operands.Add(rule);

            return this;
        }

        // operators built from symbols

        public ExpressionLanguageBuilder Prefix<T, TResult>(string rule, string symbol, Func<T, TResult> handler,
            string name = null, string[] into = null) where T : INode where TResult : INode =>
            Prefix(rule, new[] { symbol }, handler, name, into);

        /// <summary>«символ аргумент». Любой из <paramref name="symbols"/>.</summary>
        public ExpressionLanguageBuilder Prefix<T, TResult>(string rule, string[] symbols, Func<T, TResult> handler,
            string name = null, string[] into = null) where T : INode where TResult : INode =>
            Declare(rule, new[] { typeof(T) }, typeof(TResult),
                groups => Sequence(Literal(symbols), Reference(groups[0])),
                Unary(handler), name, into);

        public ExpressionLanguageBuilder Postfix<T, TResult>(string rule, string symbol, Func<T, TResult> handler,
            string name = null, string[] into = null) where T : INode where TResult : INode =>
            Postfix(rule, new[] { symbol }, handler, name, into);

        /// <summary>«аргумент символ».</summary>
        public ExpressionLanguageBuilder Postfix<T, TResult>(string rule, string[] symbols, Func<T, TResult> handler,
            string name = null, string[] into = null) where T : INode where TResult : INode =>
            Declare(rule, new[] { typeof(T) }, typeof(TResult),
                groups => Sequence(Reference(groups[0]), Literal(symbols)),
                Unary(handler), name, into);

        public ExpressionLanguageBuilder Infix<T1, T2, TResult>(string rule, string symbol,
            Func<T1, T2, TResult> handler, string name = null, string[] into = null)
            where T1 : INode where T2 : INode where TResult : INode =>
            Infix(rule, new[] { symbol }, handler, name, into);

        /// <summary>«аргумент символ аргумент».</summary>
        public ExpressionLanguageBuilder Infix<T1, T2, TResult>(string rule, string[] symbols,
            Func<T1, T2, TResult> handler, string name = null, string[] into = null)
            where T1 : INode where T2 : INode where TResult : INode =>
            Declare(rule, new[] { typeof(T1), typeof(T2) }, typeof(TResult),
                groups => Sequence(Reference(groups[0]), Literal(symbols), Reference(groups[1])),
                Binary(handler), name, into);

        // operators with their own pattern: the handler takes the pattern's arguments in order

        public ExpressionLanguageBuilder Operator<T, TResult>(string rule, Pattern pattern, Func<T, TResult> handler,
            string name = null, string[] into = null) where T : INode where TResult : INode =>
            Declare(rule, new[] { typeof(T) }, typeof(TResult), _ => pattern, Unary(handler), name, into);

        public ExpressionLanguageBuilder Operator<T1, T2, TResult>(string rule, Pattern pattern,
            Func<T1, T2, TResult> handler, string name = null, string[] into = null)
            where T1 : INode where T2 : INode where TResult : INode =>
            Declare(rule, new[] { typeof(T1), typeof(T2) }, typeof(TResult), _ => pattern, Binary(handler), name, into);

        public ExpressionLanguageBuilder Operator<T1, T2, T3, TResult>(string rule, Pattern pattern,
            Func<T1, T2, T3, TResult> handler, string name = null, string[] into = null)
            where T1 : INode where T2 : INode where T3 : INode where TResult : INode =>
            Declare(rule, new[] { typeof(T1), typeof(T2), typeof(T3) }, typeof(TResult), _ => pattern,
                handler is null ? null : Handler.Ternary<T1, T2, T3>((a, b, c) => handler(a, b, c)), name, into);

        /// <summary>
        /// Повтор: первый аргумент паттерна строится заново столько раз, сколько дал второй
        /// (<see cref="Handler.Repeat{T, TCount}"/>), так что у каждой копии свои броски и своё поддерево.
        /// </summary>
        public ExpressionLanguageBuilder Repetition<T, TCount, TResult>(string rule, Pattern pattern,
            Func<TCount, int> count, Func<IReadOnlyList<T>, TResult> handler, string name = null, string[] into = null)
            where T : INode where TCount : INode where TResult : INode
        {
            ArgumentNullException.ThrowIfNull(handler);

            return Declare(rule, new[] { typeof(T), typeof(TCount) }, typeof(TResult), _ => pattern,
                Handler.Repeat<T, TCount>(count, x => handler(x)), name, into);
        }

        /// <summary>Правило с единственным аргументом-списком (Loop / SeparatedBy).</summary>
        public ExpressionLanguageBuilder ListOperator<TItem, TResult>(string rule, Pattern pattern,
            Func<IReadOnlyList<TItem>, TResult> handler, string name = null, string[] into = null)
            where TItem : INode where TResult : INode =>
            Declare(rule, new[] { typeof(TItem) }, typeof(TResult), _ => pattern,
                handler is null ? null : Handler.List<TItem>(x => handler(x)), name, into);

        /// <summary>
        /// Скобки вокруг значения любого объявленного типа: вариант <c>rule&lt;тип&gt;</c> на каждый тип,
        /// результат того же типа. При совпадении текста предпочитается тип, объявленный раньше.
        /// </summary>
        public ExpressionLanguageBuilder Brackets(string rule, string open, string close, string name = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(rule);
            ArgumentException.ThrowIfNullOrEmpty(open);
            ArgumentException.ThrowIfNullOrEmpty(close);

            _brackets.Add(new BracketsDeclaration(rule, open, close));

            if (name is not null)
                _language.Name(rule, name);

            return this;
        }

        // plain rules and handlers

        /// <summary>Правило и (необязательно) его обработчик. Без обработчика правило разбирается, но не строится.</summary>
        public ExpressionLanguageBuilder Rule(string name, Pattern pattern, Handler handler = null)
        {
            _language.Rule(name, pattern);

            if (handler is not null)
                _handlers.Handle(name, handler);

            return this;
        }

        /// <summary>Обработчик для правила, объявленного отдельно, или для всех правил группы.</summary>
        public ExpressionLanguageBuilder Handle(string ruleOrGroup, Handler handler)
        {
            _handlers.Handle(ruleOrGroup, handler);
            return this;
        }

        /// <summary>Перегрузка из <see cref="ExpressionLanguageBuilderExtensions.Overloaded"/> без обработчиков: варианты только разбираются.</summary>
        internal ExpressionLanguageBuilder DeclareOverload(OverloadDeclaration overload)
        {
            overload.DeclareIn(_language.Engine);
            return this;
        }

        /// <summary>Перегрузка из <see cref="ExpressionLanguageBuilderExtensions.Overloaded"/> с обработчиком каждого варианта.</summary>
        internal ExpressionLanguageBuilder DeclareOverload(OverloadDeclaration overload, VariantHandlers handlers)
        {
            DeclareOverload(_language, _handlers, overload, handlers);
            return this;
        }

        private static void DeclareOverload(LanguageBuilder language, HandlersTableBuilder handlers,
            OverloadDeclaration overload, VariantHandlers variantHandlers)
        {
            overload.DeclareIn(language.Engine);

            foreach (OverloadVariant variant in overload.Variants)
                handlers.Handle(variant.Name, variantHandlers.For(variant));
        }

        // relations

        /// <inheritdoc cref="LanguageBuilder.Group"/>
        public ExpressionLanguageBuilder Group(string name, params string[] members) =>
            With(x => x.Group(name, members));

        /// <inheritdoc cref="LanguageBuilder.Prefer"/>
        public ExpressionLanguageBuilder Prefer(string preferred, string over) =>
            With(x => x.Prefer(preferred, over));

        /// <inheritdoc cref="LanguageBuilder.Tighter"/>
        public ExpressionLanguageBuilder Tighter(string tighter, string looser) =>
            With(x => x.Tighter(tighter, looser));

        /// <inheritdoc cref="GrammarBuilderExtensions.Precedence"/>
        public ExpressionLanguageBuilder Precedence(params string[] levels) =>
            With(x => x.Engine.Precedence(levels));

        /// <inheritdoc cref="GrammarBuilder.LeftAssociative"/>
        public ExpressionLanguageBuilder LeftAssociative(params string[] names) =>
            With(x => x.Engine.LeftAssociative(names));

        /// <inheritdoc cref="GrammarBuilder.RightAssociative"/>
        public ExpressionLanguageBuilder RightAssociative(params string[] names) =>
            With(x => x.Engine.RightAssociative(names));

        /// <summary>
        /// Как использовать узел <typeparamref name="TSource"/> там, где ожидается <typeparamref name="TResult"/>.
        /// Учитывается и при выборе групп результата операторов.
        /// </summary>
        public ExpressionLanguageBuilder Cast<TSource, TResult>(Func<TSource, TResult> cast)
            where TSource : INode where TResult : INode
        {
            _handlers.Cast(cast);
            return this;
        }

        /// <summary>Разворачивает объявления в правила и обработчики и собирает язык.</summary>
        public ExpressionLanguage Build()
        {
            LanguageBuilder language = _language.Clone();
            HandlersTableBuilder handlers = _handlers.Clone();
            List<string> errors = new();

            foreach (IGrouping<string, OperatorDeclaration> declarations in _operators.GroupBy(x => x.Rule))
                DeclareRule(language, handlers, declarations.ToArray(), errors);

            string[] typeGroups = _types.Select(x => x.Group).ToArray();

            foreach (BracketsDeclaration brackets in _brackets)
                DeclareOverload(language, handlers, new OverloadDeclaration(
                    brackets.Rule,
                    typeGroups.Select(x => new OverloadSignature(x)).ToArray(),
                    x => Sequence(Literal(brackets.Open), Reference(x[0]), Literal(brackets.Close)),
                    ResultGroups.ByType,
                    preferInOrder: true),
                    new VariantHandlers(_ => Handler.PassThrough));

            if (errors.Count > 0)
                throw new GrammarException(errors);

            Language built = language.Build();
            HandlersTable table = handlers.Build(built.Grammar);

            return new ExpressionLanguage(built, table, new ExpressionNames(built.Names, _typeNames.ToArray()),
                _operands.Distinct().ToArray(), Clone());
        }

        private void DeclareRule(LanguageBuilder language, HandlersTableBuilder handlers,
            OperatorDeclaration[] declarations, List<string> errors)
        {
            string rule = declarations[0].Rule;
            bool overloaded = declarations.Length > 1;
            bool undeclaredTypes = false;

            foreach (OperatorDeclaration declaration in declarations)
            {
                Type[] missing = declaration.Operands.Where(x => !TryGetGroup(x, out _)).ToArray();

                if (missing.Length == 0)
                    continue;

                errors.Add($"'{rule}' takes {string.Join(", ", missing.Select(x => x.Name))}, " +
                           "which is not declared with Type<T>().");
                undeclaredTypes = true;
            }

            if (undeclaredTypes)
                return;

            OverloadNaming naming = new(rule, declarations.Select(SignatureOf));
            List<string> variants = new();

            foreach (OperatorDeclaration declaration in declarations)
            {
                OverloadSignature signature = SignatureOf(declaration);
                string variant = overloaded ? naming.VariantOf(signature).Name : rule;

                if (variants.Contains(variant))
                {
                    errors.Add($"'{rule}' is declared twice with the same argument types ({variant}).");
                    continue;
                }

                string[] resultGroups = declaration.Into ?? ResultGroupsOf(declaration.Result);

                if (resultGroups.Length == 0)
                {
                    errors.Add($"'{rule}' returns {declaration.Result.Name}, which is none of the declared types; " +
                               "specify the result groups with 'into'.");
                    continue;
                }

                language.Rule(variant, declaration.Pattern(signature));

                if (declaration.Handler is not null)
                    handlers.Handle(variant, declaration.Handler);

                foreach (string group in resultGroups)
                    language.Group(group, variant);

                variants.Add(variant);
            }

            // the name of an overloaded operator goes to the group over its variants
            if (declarations.Select(x => x.Name).FirstOrDefault(x => x is not null) is { } name)
                language.Name(rule, name);

            if (!overloaded)
                return;

            language.Group(rule, variants.ToArray());

            for (int i = 0; i < variants.Count; i++)
            for (int j = i + 1; j < variants.Count; j++)
                language.Prefer(variants[i], variants[j]);
        }

        private bool TryGetGroup(Type clr, out string group)
        {
            group = _types.FirstOrDefault(x => x.Clr == clr)?.Group;
            return group is not null;
        }

        /// <summary>Группы аргументов оператора (все его типы объявлены — проверено в <see cref="DeclareRule"/>).</summary>
        private OverloadSignature SignatureOf(OperatorDeclaration declaration) =>
            new(declaration.Operands.Select(x => TryGetGroup(x, out string group)
                ? group
                : throw new InvalidOperationException($"{x.Name} is not declared with Type<T>().")));

        /// <summary>Группы типов, к которым результат подходит напрямую или через объявленное приведение.</summary>
        private string[] ResultGroupsOf(Type result) =>
            _types
                .Where(t => t.Clr.IsAssignableFrom(result) ||
                            _handlers.Casters.Any(c => c.Source.IsAssignableFrom(result) && t.Clr.IsAssignableFrom(c.Result)))
                .Select(t => t.Group)
                .ToArray();

        private ExpressionLanguageBuilder Declare(string rule, Type[] operands, Type result,
            Func<OverloadSignature, Pattern> pattern, Handler handler, string name, string[] into)
        {
            ArgumentException.ThrowIfNullOrEmpty(rule);

            _operators.Add(new OperatorDeclaration(rule, operands, result, pattern, handler, name, into));
            return this;
        }

        private ExpressionLanguageBuilder With(Action<LanguageBuilder> declare)
        {
            declare(_language);
            return this;
        }

        private static Handler Unary<T, TResult>(Func<T, TResult> handler) where T : INode where TResult : INode =>
            handler is null ? null : Handler.Unary<T>(x => handler(x));

        private static Handler Binary<T1, T2, TResult>(Func<T1, T2, TResult> handler)
            where T1 : INode where T2 : INode where TResult : INode =>
            handler is null ? null : Handler.Binary<T1, T2>((a, b) => handler(a, b));

        private sealed class TypeDeclaration
        {
            public readonly Type Clr;
            public readonly string Group;

            public TypeDeclaration(Type clr, string group)
            {
                Clr = clr;
                Group = group;
            }
        }

        private sealed class OperatorDeclaration
        {
            public readonly string Rule;
            public readonly Type[] Operands;
            public readonly Type Result;
            public readonly Func<OverloadSignature, Pattern> Pattern;
            public readonly Handler Handler;
            public readonly string Name;
            public readonly string[] Into;

            public OperatorDeclaration(string rule, Type[] operands, Type result,
                Func<OverloadSignature, Pattern> pattern, Handler handler, string name, string[] into)
            {
                Rule = rule;
                Operands = operands;
                Result = result;
                Pattern = pattern;
                Handler = handler;
                Name = name;
                Into = into;
            }
        }

        private sealed class BracketsDeclaration
        {
            public readonly string Rule;
            public readonly string Open;
            public readonly string Close;

            public BracketsDeclaration(string rule, string open, string close)
            {
                Rule = rule;
                Open = open;
                Close = close;
            }
        }
    }
}

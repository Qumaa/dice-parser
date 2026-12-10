using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Превращает объявления в набор продукций: вложенные Seq разворачиваются, а Opt, Loop и
    /// вложенные Any становятся вспомогательными нетерминалами.
    /// </summary>
    internal sealed class GrammarCompiler
    {
        private readonly GrammarDefinition _definition;
        private readonly List<NonTerminal> _nonTerminals = new();
        private readonly List<Production> _productions = new();
        private readonly Dictionary<string, NonTerminal> _named = new();
        private readonly List<string> _errors = new();
        private readonly List<ExcludedSlot> _exclusions = new();
        private int _terminalCount;

        private GrammarCompiler(GrammarDefinition definition) =>
            _definition = definition;

        public static Grammar Compile(GrammarDefinition definition) =>
            new GrammarCompiler(definition).Compile();

        private Grammar Compile()
        {
            DeclareNames();

            foreach (RuleDeclaration rule in _definition.Rules)
                CompileRule((RuleSymbol)_named[rule.Name], rule.Pattern);

            foreach (string group in _definition.GroupOrder)
                if (_named[group] is GroupSymbol symbol)
                    CompileGroup(symbol, _definition.Groups[group]);

            ValidateLoops();

            // relations only need names, so their errors are collected together with the structural ones
            RelationTable relations = RelationTable.Build(_definition, _named, _nonTerminals, _exclusions, _errors);
            ThrowIfErrors();

            Grammar grammar = new(_definition, _named, _nonTerminals, relations);

            foreach (OptionalSymbol optional in _nonTerminals.OfType<OptionalSymbol>())
                if (optional.DefaultValue is not null)
                    grammar.ResolveDefault(optional, _errors);

            ThrowIfErrors();
            return grammar;
        }

        private void DeclareNames()
        {
            foreach (RuleDeclaration rule in _definition.Rules)
                _named.Add(rule.Name, Register(new RuleSymbol(_nonTerminals.Count, rule.Name)));

            foreach (string group in _definition.GroupOrder)
            {
                if (_named.ContainsKey(group))
                {
                    _errors.Add($"'{group}' is declared both as a rule and as a group.");
                    continue;
                }

                _named.Add(group, Register(new GroupSymbol(_nonTerminals.Count, group)));
            }
        }

        private void CompileRule(RuleSymbol rule, Pattern pattern)
        {
            Pattern[] alternatives = pattern is ChoicePattern choice ? choice.Alternatives : new[] { pattern };

            foreach (Pattern alternative in alternatives)
                Write(alternative, rule.Name).Finish((id, symbols, joins) =>
                    new RuleProduction(id, rule, symbols, joins));
        }

        private void CompileGroup(GroupSymbol group, List<string> members)
        {
            foreach (string member in members)
            {
                if (_named.TryGetValue(member, out NonTerminal target))
                    Add(new UnwrapProduction(_productions.Count, group, new Symbol[] { target }, new Join[0]));
                else
                    _errors.Add($"Group '{group.Name}' references unknown name '{member}'.");
            }
        }

        private SequenceWriter Write(Pattern pattern, string context)
        {
            SequenceWriter writer = new(this, context);
            writer.Write(pattern);
            return writer;
        }

        private Production Add(Production production)
        {
            _productions.Add(production);
            production.Owner.Productions.Add(production);

            return production;
        }

        private T Register<T>(T nonTerminal) where T : NonTerminal
        {
            _nonTerminals.Add(nonTerminal);
            return nonTerminal;
        }

        private string HelperName(string context, string kind) =>
            $"{context}#{kind}{_nonTerminals.Count}";

        private TransparentSymbol CompileChoice(IEnumerable<Pattern> alternatives, string context, string kind)
        {
            TransparentSymbol helper = Register(new TransparentSymbol(_nonTerminals.Count, HelperName(context, kind)));

            foreach (Pattern alternative in alternatives)
                Write(alternative, context).Finish((id, symbols, joins) =>
                    new UnwrapProduction(id, helper, symbols, joins));

            return helper;
        }

        private OptionalSymbol CompileOptional(OptionalPattern optional, string context)
        {
            TransparentSymbol defaultSource = optional.DefaultValue is null
                ? null
                : CompileChoice(new[] { optional.Inner }, context, "default");

            OptionalSymbol helper = Register(new OptionalSymbol(
                _nonTerminals.Count,
                HelperName(context, "opt"),
                optional.DefaultValue,
                defaultSource
                ));

            Write(optional.Inner, context).Finish((id, symbols, joins) =>
                new UnwrapProduction(id, helper, symbols, joins));
            Add(new MissingProduction(_productions.Count, helper));

            return helper;
        }

        private ListSymbol CompileLoop(LoopPattern loop, string context)
        {
            int itemLength = Measure(loop.Item);
            int separatorLength = loop.Separator is null ? 0 : Measure(loop.Separator);

            ListSymbol helper = Register(new ListSymbol(
                _nonTerminals.Count, HelperName(context, "list"), itemLength, separatorLength));

            if (loop.Separator is not null && loop.Min == 0)
            {
                // [] | [item (sep item)*] — the step of a separated list can't start from an empty list
                ListSymbol inner = CompileLoop(new LoopPattern(loop.Item, loop.Separator, 1), context);

                Add(new ListBaseProduction(_productions.Count, helper, new Symbol[0], new Join[0]));
                Add(new ListWrapProduction(_productions.Count, helper, inner));

                return helper;
            }

            SequenceWriter baseWriter = new(this, context);

            for (int i = 0; i < loop.Min; i++)
            {
                if (i > 0 && loop.Separator is not null)
                    baseWriter.Write(loop.Separator);

                baseWriter.Write(loop.Item);
            }

            baseWriter.Finish((id, symbols, joins) => new ListBaseProduction(id, helper, symbols, joins));

            SequenceWriter stepWriter = new(this, context);
            stepWriter.WriteSymbol(helper);

            if (loop.Separator is not null)
                stepWriter.Write(loop.Separator);

            stepWriter.Write(loop.Item);
            stepWriter.Finish((id, symbols, joins) => new ListStepProduction(id, helper, symbols, joins));

            return helper;
        }

        /// <summary>Сколько символов займёт паттерн, будучи вписанным в последовательность.</summary>
        private static int Measure(Pattern pattern) =>
            pattern switch
            {
                SequencePattern seq => seq.Items.Sum(Measure),
                ExceptPattern except => Measure(except.Inner),
                JoinPattern => 0,
                _ => 1
            };

        private void ValidateLoops()
        {
            bool[] nullable = ComputeNullable();

            foreach (ListStepProduction step in _productions.OfType<ListStepProduction>())
            {
                bool stepIsNullable = step.Symbols.Skip(1).All(x => x is NonTerminal nt && nullable[nt.Index]);

                if (stepIsNullable)
                    _errors.Add($"A loop in '{step.Owner.DeclaredIn}' repeats an element that can match empty input.");
            }
        }

        private bool[] ComputeNullable()
        {
            bool[] nullable = new bool[_nonTerminals.Count];
            bool changed = true;

            while (changed)
            {
                changed = false;

                foreach (Production production in _productions)
                {
                    if (nullable[production.Owner.Index])
                        continue;

                    if (production.Symbols.All(x => x is NonTerminal nt && nullable[nt.Index]))
                    {
                        nullable[production.Owner.Index] = true;
                        changed = true;
                    }
                }
            }

            return nullable;
        }

        private void ThrowIfErrors()
        {
            if (_errors.Count > 0)
                throw new GrammarException(_errors);
        }

        private delegate Production ProductionFactory(int id, Symbol[] symbols, Join[] joins);

        private sealed class SequenceWriter
        {
            private readonly GrammarCompiler _compiler;
            private readonly string _context;
            private readonly List<Symbol> _symbols = new();
            private readonly List<Join> _joins = new();
            private readonly List<PendingExclusion> _pendingExclusions = new();

            // the join before the next element: the default one unless a marker said otherwise
            private Join _next = Join.Layout;
            private string _marker = string.Empty;

            public SequenceWriter(GrammarCompiler compiler, string context)
            {
                _compiler = compiler;
                _context = context;
            }

            public void Write(Pattern pattern)
            {
                switch (pattern)
                {
                    case SequencePattern seq:
                        foreach (Pattern item in seq.Items)
                            Write(item);
                        break;

                    case JoinPattern join:
                        if (_symbols.Count == 0)
                            _compiler._errors.Add($"{join.Name}() at the start of a sequence in '{_context}'.");

                        _next = join.Join;
                        _marker = join.Name;
                        break;

                    case TerminalPattern terminal:
                        WriteSymbol(new TerminalSymbol(_compiler._terminalCount++, terminal.Matcher));
                        break;

                    case ReferencePattern reference:
                        if (_compiler._named.TryGetValue(reference.Name, out NonTerminal target))
                            WriteSymbol(target);
                        else
                            _compiler._errors.Add($"'{_context}' references unknown name '{reference.Name}'.");
                        break;

                    case ChoicePattern choice:
                        WriteSymbol(_compiler.CompileChoice(choice.Alternatives, _context, "any"));
                        break;

                    case ExceptPattern except:
                        WriteExcept(except);
                        break;

                    case OptionalPattern optional:
                        WriteSymbol(_compiler.CompileOptional(optional, _context));
                        break;

                    case LoopPattern loop:
                        WriteSymbol(_compiler.CompileLoop(loop, _context));
                        break;
                }
            }

            public void WriteSymbol(Symbol symbol)
            {
                if (_symbols.Count > 0)
                    _joins.Add(_next);

                _next = Join.Layout;
                _marker = string.Empty;
                _symbols.Add(symbol);
            }

            public void Finish(ProductionFactory factory)
            {
                if (_next != Join.Layout)
                    _compiler._errors.Add($"{_marker}() at the end of a sequence in '{_context}'.");

                Production production = _compiler.Add(factory(_compiler._productions.Count, _symbols.ToArray(), _joins.ToArray()));

                if (_pendingExclusions.Count == 0)
                    return;

                // a helper (Optional, Loop, nested Any) has no node of its own, so its slots can't be checked
                if (production is not RuleProduction rule)
                {
                    _compiler._errors.Add($"Except() in '{_context}' must be an element of the rule itself, " +
                                          "not of an Optional, a Loop or a nested Any.");
                    return;
                }

                foreach (PendingExclusion pending in _pendingExclusions)
                    _compiler._exclusions.Add(new ExcludedSlot(rule, pending.Slot, pending.Names));
            }

            private void WriteExcept(ExceptPattern except)
            {
                // the excluded names are rules, so only a slot that holds a rule node can exclude them
                if (except.Inner is not (ReferencePattern or ChoicePattern))
                {
                    _compiler._errors.Add($"Except() in '{_context}' must wrap a Reference.");
                    return;
                }

                Write(except.Inner);
                _pendingExclusions.Add(new PendingExclusion(_symbols.Count - 1, except.Names));
            }

            /// <summary>Запрет на позиции продукции, которая ещё пишется.</summary>
            private sealed class PendingExclusion
            {
                public readonly int Slot;
                public readonly string[] Names;

                public PendingExclusion(int slot, string[] names)
                {
                    Slot = slot;
                    Names = names;
                }
            }
        }
    }

    /// <summary>Из <see cref="Pattern.Except"/>: на позиции <see cref="Slot"/> продукции не могут стоять <see cref="Names"/>.</summary>
    internal sealed class ExcludedSlot
    {
        public readonly RuleProduction Production;
        public readonly int Slot;
        public readonly string[] Names;

        public ExcludedSlot(RuleProduction production, int slot, string[] names)
        {
            Production = production;
            Slot = slot;
            Names = names;
        }
    }
}

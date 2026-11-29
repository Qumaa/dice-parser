using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Начало объявления перегрузки: первая <c>Signature(...)</c> выбирает число типов, и дальше цепочка
    /// продолжается построителем с ровно таким числом типов в каждой сигнатуре и в каждой лямбде.
    /// <code>
    /// Overloaded("compare")
    ///     .Signature("int", "int")
    ///     .Signature("seq", "int")
    ///     .CompleteAs((first, second) => Sequence(Reference(first), Literal("="), Reference(second)))
    /// </code>
    /// Каждая сигнатура даёт отдельное правило-вариант (<c>compare&lt;int&gt;</c>, <c>compare&lt;seq,int&gt;</c>),
    /// а все варианты собираются в группу <c>compare</c>, так что отношения можно объявлять сразу для всех.
    /// </summary>
    /// <typeparam name="TParent">Построитель, к которому вернёт <c>CompleteAs</c>.</typeparam>
    public sealed class OverloadBuilder<TParent>
    {
        private readonly OverloadTarget<TParent> _target;

        /// <param name="declare">Как построитель <paramref name="parent"/> принимает готовую перегрузку.</param>
        internal OverloadBuilder(TParent parent, string name, Func<TParent, OverloadDeclaration, TParent> declare)
        {
            GrammarBuilder.ValidateName(name);
            ArgumentNullException.ThrowIfNull(parent);
            ArgumentNullException.ThrowIfNull(declare);

            _target = new OverloadTarget<TParent>(parent, name, declare);
        }

        public Overload1<TParent> Signature(string type) =>
            new Overload1<TParent>(_target).Signature(type);

        public Overload2<TParent> Signature(string first, string second) =>
            new Overload2<TParent>(_target).Signature(first, second);

        public Overload3<TParent> Signature(string first, string second, string third) =>
            new Overload3<TParent>(_target).Signature(first, second, third);

        public Overload4<TParent> Signature(string first, string second, string third, string fourth) =>
            new Overload4<TParent>(_target).Signature(first, second, third, fourth);

        /// <summary>По сигнатуре из одного типа на каждый из <paramref name="types"/>.</summary>
        public Overload1<TParent> Each(params string[] types)
        {
            ArgumentNullException.ThrowIfNull(types);

            if (types.Length == 0)
                throw new ArgumentException("At least one type is required.", nameof(types));

            Overload1<TParent> overload = new(_target);

            foreach (string type in types.Distinct())
                overload.Signature(type);

            return overload;
        }
    }

    /// <summary>Построитель, которому достанется перегрузка, её имя и способ её передать.</summary>
    internal sealed class OverloadTarget<TParent>
    {
        public TParent Parent { get; }

        public string Name { get; }

        private readonly Func<TParent, OverloadDeclaration, TParent> _declare;

        public OverloadTarget(TParent parent, string name, Func<TParent, OverloadDeclaration, TParent> declare)
        {
            Parent = parent;
            Name = name;
            _declare = declare;
        }

        public TParent Declare(OverloadDeclaration declaration) =>
            _declare(Parent, declaration);
    }

    /// <summary>Общее для построителей перегрузок с любым числом типов.</summary>
    public abstract class OverloadSignatures<TParent, TSelf> where TSelf : OverloadSignatures<TParent, TSelf>
    {
        private readonly OverloadTarget<TParent> _target;
        private readonly List<OverloadSignature> _signatures = new();
        private ResultGroups _resultGroups = ResultGroups.ByType;
        private bool _preferInOrder;

        private protected OverloadSignatures(OverloadTarget<TParent> target) =>
            _target = target;

        private TSelf Self => (TSelf)this;

        /// <summary>Построитель, к которому вернётся цепочка (для расширений поверх движка).</summary>
        internal TParent Parent => _target.Parent;

        /// <summary>
        /// Все варианты попадают в группы <paramref name="groups"/>. По умолчанию вариант попадает в группу своего
        /// типа, если все места сигнатуры одного типа, и никуда — иначе.
        /// </summary>
        public TSelf Returns(params string[] groups)
        {
            _resultGroups = new FixedResultGroups(groups);
            return Self;
        }

        /// <summary>Варианты не попадают ни в какую группу, кроме группы перегрузки.</summary>
        public TSelf ReturnsNothing()
        {
            _resultGroups = ResultGroups.None;
            return Self;
        }

        /// <summary>Если один текст читается несколькими вариантами, предпочесть объявленный раньше.</summary>
        public TSelf PreferInOrder()
        {
            _preferInOrder = true;
            return Self;
        }

        /// <summary>Готовая перегрузка с паттерном вариантов — без передачи построителю (для расширений поверх движка).</summary>
        internal OverloadDeclaration Declare(Func<OverloadSignature, Pattern> pattern) =>
            new(_target.Name, _signatures.ToArray(), pattern, _resultGroups, _preferInOrder);

        private protected TSelf AddSignature(params string[] types)
        {
            _signatures.Add(new OverloadSignature(types));
            return Self;
        }

        private protected TSelf SetResultGroups(Func<OverloadSignature, IEnumerable<string>> groups)
        {
            _resultGroups = new PerSignatureResultGroups(groups);
            return Self;
        }

        private protected TParent Complete(Func<OverloadSignature, Pattern> pattern) =>
            _target.Declare(Declare(pattern));
    }

    public sealed class Overload1<TParent> : OverloadSignatures<TParent, Overload1<TParent>>
    {
        internal Overload1(OverloadTarget<TParent> target) : base(target) { }

        public Overload1<TParent> Signature(string type) =>
            AddSignature(type);

        /// <summary>Группы результата для каждого варианта (пустой набор — никуда).</summary>
        public Overload1<TParent> Returns(Func<string, IEnumerable<string>> groups)
        {
            ArgumentNullException.ThrowIfNull(groups);
            return SetResultGroups(x => groups(x[0]));
        }

        /// <summary>Паттерн варианта по его типу.</summary>
        public TParent CompleteAs(Func<string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0]));
        }
    }

    public sealed class Overload2<TParent> : OverloadSignatures<TParent, Overload2<TParent>>
    {
        internal Overload2(OverloadTarget<TParent> target) : base(target) { }

        public Overload2<TParent> Signature(string first, string second) =>
            AddSignature(first, second);

        /// <summary>Группы результата для каждого варианта (пустой набор — никуда).</summary>
        public Overload2<TParent> Returns(Func<string, string, IEnumerable<string>> groups)
        {
            ArgumentNullException.ThrowIfNull(groups);
            return SetResultGroups(x => groups(x[0], x[1]));
        }

        /// <summary>Паттерн варианта по его типам.</summary>
        public TParent CompleteAs(Func<string, string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0], x[1]));
        }
    }

    public sealed class Overload3<TParent> : OverloadSignatures<TParent, Overload3<TParent>>
    {
        internal Overload3(OverloadTarget<TParent> target) : base(target) { }

        public Overload3<TParent> Signature(string first, string second, string third) =>
            AddSignature(first, second, third);

        /// <summary>Группы результата для каждого варианта (пустой набор — никуда).</summary>
        public Overload3<TParent> Returns(Func<string, string, string, IEnumerable<string>> groups)
        {
            ArgumentNullException.ThrowIfNull(groups);
            return SetResultGroups(x => groups(x[0], x[1], x[2]));
        }

        /// <summary>Паттерн варианта по его типам.</summary>
        public TParent CompleteAs(Func<string, string, string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0], x[1], x[2]));
        }
    }

    public sealed class Overload4<TParent> : OverloadSignatures<TParent, Overload4<TParent>>
    {
        internal Overload4(OverloadTarget<TParent> target) : base(target) { }

        public Overload4<TParent> Signature(string first, string second, string third, string fourth) =>
            AddSignature(first, second, third, fourth);

        /// <summary>Группы результата для каждого варианта (пустой набор — никуда).</summary>
        public Overload4<TParent> Returns(Func<string, string, string, string, IEnumerable<string>> groups)
        {
            ArgumentNullException.ThrowIfNull(groups);
            return SetResultGroups(x => groups(x[0], x[1], x[2], x[3]));
        }

        /// <summary>Паттерн варианта по его типам.</summary>
        public TParent CompleteAs(Func<string, string, string, string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0], x[1], x[2], x[3]));
        }
    }
}

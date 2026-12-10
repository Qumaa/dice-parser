namespace DiceRoll.FluentExtensions
{
    public static class OperationExtensions
    {
        public static IAssertion And(this IAssertion node, IAssertion other) =>
            Node.Operator.And(node, other);
            
        public static IAssertion Or(this IAssertion node, IAssertion other) =>
            Node.Operator.Or(node, other);
            
        public static IAssertion Equal(this IAssertion node, IAssertion other) =>
            Node.Operator.Equal(node, other);
        
        public static IAssertion NotEqual(this IAssertion node, IAssertion other) =>
            Node.Operator.NotEqual(node, other);
            
        public static IAssertion Not(this IAssertion node) =>
            Node.Operator.Not(node);

        /// <summary>Значение операции, а если его нет — значение <paramref name="fallback"/>.</summary>
        public static INumeric Otherwise(this IOperation operation, INumeric fallback) =>
            Node.Value.WithFallback(operation, fallback);

        /// <summary>Значение операции как число: 0, если значения нет.</summary>
        public static INumeric OrZero(this IOperation operation) =>
            Node.Value.OrZero(operation);
    }
}

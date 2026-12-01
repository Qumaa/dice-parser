namespace DiceRoll.Rendering
{
    /// <summary>
    /// Куда уходит вывод команд: в однократном режиме — сразу в консоль (<see cref="BlockPrinter"/>),
    /// в интерактивном — в историю, которая раскладывает его заново при каждой смене размера окна.
    /// </summary>
    public abstract class BlockOutput
    {
        public abstract void Write(Block block);
    }
}

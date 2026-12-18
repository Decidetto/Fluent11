using System;
using System.Globalization;

namespace Fluent11Helper
{
    internal sealed class UnlockRow
    {
        public string Name { get; private set; }
        public string Description { get; private set; }
        public string Game { get; private set; }
        public string Icon { get; private set; }
        public string Rarity { get; private set; }
        public string RarityText { get; private set; }
        public string Time { get; private set; }

        public static UnlockRow From(object item, string time)
        {
            return new UnlockRow
            {
                Name = Reflect.GetMember(item, "DisplayName") as string,
                Description = Reflect.GetMember(item, "Description") as string,
                Game = Reflect.GetMember(Reflect.GetMember(item, "Game"), "Name") as string,
                Icon = Reflect.GetMember(item, "Icon") as string,
                Rarity = Reflect.GetMember(item, "Rarity")?.ToString(),
                RarityText = Reflect.GetMember(item, "RarityText") as string
                    ?? (Reflect.GetMember(item, "Percent") is IConvertible percent
                        ? percent.ToDouble(CultureInfo.InvariantCulture).ToString("0.#", CultureInfo.CurrentCulture) + " %"
                        : null),
                Time = time
            };
        }
    }
}

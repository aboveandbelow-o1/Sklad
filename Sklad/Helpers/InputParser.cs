using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Helpers
{
    // checks numbers typed in the form
    public static class InputParser
    {
        // whole number bigger than 0
        public static bool TryParseQuantity(string? text, out int quantity)
        {
            quantity = 0;
            if (text == null)
            {
                return false;
            }
            if (!int.TryParse(text.Trim(), out quantity))
            {
                return false;
            }
            return quantity > 0;
        }

        // price: both comma and dot are ok, max 2 digits after the point
        public static bool TryParsePrice(string? text, out decimal price)
        {
            price = 0;
            if (text == null)
            {
                return false;
            }
            string value = text.Trim().Replace(',', '.');
            if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price))
            {
                return false;
            }
            if (price < 0)
            {
                return false;
            }
            return price * 100 == Math.Floor(price * 100);
        }
    }
}

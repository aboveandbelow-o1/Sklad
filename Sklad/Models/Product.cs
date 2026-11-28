using System.Text.Json.Serialization;

namespace sklad.Models;

public class Product
{
    // Артикул — унікальний ключ товару (на нього посилаються накладні).
    public string Article { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public int CategoryId { get; set; }

    // Дата створення позиції в каталозі. Для старих записів може бути невідомою.
    public DateTime? AddedAt { get; set; }

    // Необов'язкова характеристика товару, а не дата придатності окремої партії.
    public int? ShelfLifeDays { get; set; }

    [JsonIgnore]
    public string AddedAtText => AddedAt?.ToString("dd.MM.yyyy HH:mm") ?? "Немає даних";

    // Назва категорії для відображення в таблиці (у JSON не зберігається).
    [JsonIgnore]
    public string CategoryName { get; set; } = string.Empty;

    // Вартість залишку = ціна × кількість (у JSON не зберігається).
    [JsonIgnore]
    public decimal Total => Price * Quantity;
}

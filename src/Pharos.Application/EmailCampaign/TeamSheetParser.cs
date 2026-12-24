using Pharos.Domain.EmailCampaign;

namespace Pharos.Application.EmailCampaign;

/// <summary>Finds columns by their header, so the team can add or move columns freely.</summary>
public static class TeamSheetParser
{
    public static IReadOnlyList<SheetRow> Parse(SheetSnapshot sheet)
    {
        var messages = Table.From(sheet.Messages, "الرسائل", "الكود", "حالة المراجعة", "الدولة", "اسم الشخص", "اسم الشركة", "البريد", "عنوان الرسالة", "نص الرسالة");
        var people = Table.From(sheet.People, "العملاء", "الكود");
        var personByCode = people.Rows.GroupBy(r => people.Get(r, "الكود")).ToDictionary(g => g.Key, g => g.First());

        var rows = new List<SheetRow>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in messages.Rows)
        {
            string Cell(string header) => messages.Get(row, header);
            var code = Cell("الكود");
            if (!seen.Add(code))
                throw new SheetUnavailableException($"الكود {code} مكرر في صفحة الرسائل. كل شخص لازم يكون له كود لوحده.");

            personByCode.TryGetValue(code, out var person);
            string Person(string header) => person is null ? "" : people.Get(person, header);
            string Link(string header) => Person(header) is var v && v.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? v : "";
            var email = Cell("البريد");

            rows.Add(new SheetRow(code, rows.Count + 1, Cell("الدولة"), Cell("اسم الشركة"), Cell("اسم الشخص"),
                Person("المسمى الوظيفي"), Cell("الإدارة"), email.Contains('@') ? email : "", Cell("حالة البريد"),
                Person("هاتف الشركة"), Link("LinkedIn"), Link("الموقع"),
                Cell("عنوان الرسالة"), Cell("نص الرسالة"), Cell("رسالة المتابعة"), Cell("حالة المراجعة")));
        }
        if (rows.Count == 0) throw new SheetUnavailableException("صفحة الرسائل فاضية.");
        return rows;
    }

    private sealed class Table(Dictionary<string, int> columns, List<IReadOnlyList<string>> rows)
    {
        public List<IReadOnlyList<string>> Rows => rows;

        public string Get(IReadOnlyList<string> row, string header) =>
            columns.TryGetValue(header, out var i) && i < row.Count ? row[i].Replace("\r\n", "\n").Trim() : "";

        public static Table From(IReadOnlyList<IReadOnlyList<string>> cells, string page, params string[] required)
        {
            var start = -1;
            for (var i = 0; i < Math.Min(cells.Count, 20) && start < 0; i++)
                if (cells[i].Any(c => c.Trim() == required[0])) start = i;
            if (start < 0) throw new SheetUnavailableException($"مش لاقي سطر العناوين في صفحة «{page}».");

            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < cells[start].Count; i++) columns.TryAdd(cells[start][i].Trim(), i);
            var missing = required.Where(h => !columns.ContainsKey(h)).ToList();
            if (missing.Count > 0)
                throw new SheetUnavailableException($"أعمدة ناقصة في صفحة «{page}»: {string.Join("، ", missing)}. رجّع أسماء الأعمدة زي ما كانت.");

            var key = columns[required[0]];
            return new Table(columns, [.. cells.Skip(start + 1).Where(r => key < r.Count && r[key].Trim().Length > 0)]);
        }
    }
}

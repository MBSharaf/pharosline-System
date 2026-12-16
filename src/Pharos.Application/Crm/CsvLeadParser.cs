using System.Text;

namespace Pharos.Application.Crm;

public sealed record ParsedCsvLeadRow(
    int RowNumber,
    string BusinessName,
    string Industry,
    string City,
    string? WebsiteUrl,
    string? Email,
    string? Phone,
    string? WhatsApp,
    string? FacebookUrl,
    string? InstagramUrl,
    string? LinkedInUrl,
    string? Notes);

public static class CsvLeadParser
{
    public static IReadOnlyList<ParsedCsvLeadRow> Parse(string csvText)
    {
        if (string.IsNullOrWhiteSpace(csvText))
            return [];

        var cleaned = csvText.TrimStart('\uFEFF');
        var rows = SplitRows(cleaned);
        if (rows.Count < 2)
            return [];

        var headerMap = BuildHeaderMap(rows[0]);
        var results = new List<ParsedCsvLeadRow>(rows.Count - 1);

        for (var i = 1; i < rows.Count; i++)
        {
            var cols = rows[i];
            if (cols.All(string.IsNullOrWhiteSpace))
                continue;

            string? Get(params string[] aliases)
            {
                foreach (var alias in aliases)
                {
                    if (headerMap.TryGetValue(alias, out var idx) && idx < cols.Count)
                    {
                        var v = cols[idx].Trim();
                        if (!string.IsNullOrEmpty(v)) return v;
                    }
                }
                return null;
            }

            var name = Get("business_name", "businessname", "company", "name", "اسم الشركة", "الاسم", "النشاط") ?? string.Empty;
            var industry = Get("industry", "category", "sector", "القطاع", "المجال") ?? "غير محدد";
            var city = Get("city", "location", "governorate", "المدينة", "المحافظة") ?? "القاهرة";
            var website = Get("website", "website_url", "url", "domain", "الموقع");
            var email = Get("email", "mail", "الإيميل", "البريد");
            var phone = Get("phone", "mobile", "tel", "الهاتف", "الموبايل", "التليفون");
            var whatsapp = Get("whatsapp", "wa", "واتساب");
            var facebook = Get("facebook", "fb", "فيسبوك");
            var instagram = Get("instagram", "ig", "إنستجرام", "انستجرام");
            var linkedin = Get("linkedin", "لينكدإن", "لينكدان");
            var notes = Get("notes", "note", "ملاحظات");

            results.Add(new ParsedCsvLeadRow(
                i + 1, name, industry, city, website, email, phone, whatsapp, facebook, instagram, linkedin, notes));
        }

        return results;
    }

    private static Dictionary<string, int> BuildHeaderMap(List<string> headerRow)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headerRow.Count; i++)
        {
            var key = headerRow[i].Trim().TrimStart('\uFEFF').ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(key) && !map.ContainsKey(key))
                map[key] = i;
        }
        return map;
    }

    private static List<List<string>> SplitRows(string text)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentField = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(ch);
                }
            }
            else
            {
                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == ',')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                        i++;

                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    if (currentRow.Count > 1 || !string.IsNullOrWhiteSpace(currentRow[0]))
                        rows.Add(currentRow);
                    currentRow = [];
                }
                else
                {
                    currentField.Append(ch);
                }
            }
        }

        currentRow.Add(currentField.ToString());
        if (currentRow.Count > 1 || !string.IsNullOrWhiteSpace(currentRow[0]))
            rows.Add(currentRow);

        return rows;
    }
}

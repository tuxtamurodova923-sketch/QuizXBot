using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

Console.OutputEncoding = Encoding.UTF8;

// ═══════════════════════════════════════════
//   SOZLAMALAR
// ═══════════════════════════════════════════
const string TOKEN = "8591198524:AAFAuG-8uonV_pDbW7R-C798gcuUv5RHd7I1";
const string API = $"https://api.telegram.org/bot{TOKEN}";

var http = new HttpClient();

// ═══════════════════════════════════════════
//   SAVOLLAR
// ═══════════════════════════════════════════
var questions = new (string Q, string[] Opts, int Ans)[]
{
    ("C# da sinf yaratish uchun qaysi kalit so'z?",
     new[]{"struct","class","interface","record"}, 1),

    ("HTML qisqartmasi?",
     new[]{"Hyper Text Markup Language","High Tech Modern Language",
           "Home Tool Markup Language","Hyperlink Text Mode"}, 0),

    ("Git da o'zgarishlarni saqlash?",
     new[]{"git save","git push","git commit","git add"}, 2),

    ("SQL da ma'lumot olish?",
     new[]{"GET","FETCH","SELECT","TAKE"}, 2),

    ("Python yaratuvchisi?",
     new[]{"James Gosling","Guido van Rossum","Bjarne Stroustrup","Dennis Ritchie"}, 1),

    ("2^10 = ?",
     new[]{"512","1024","2048","256"}, 1),

    ("√144 = ?",
     new[]{"11","13","12","14"}, 2),

    ("0! = ?",
     new[]{"0","1","Aniqlanmagan","∞"}, 1),

    ("O'zbekiston mustaqillik kuni?",
     new[]{"1-sentabr","31-avgust","8-dekabr","21-mart"}, 0),

    ("Eng katta okean?",
     new[]{"Atlantika","Hind","Arktika","Tinch"}, 3),
};

// ═══════════════════════════════════════════
//   SESSION (kim qaysi savolda)
// ═══════════════════════════════════════════
var sessions = new Dictionary<long, (int idx, int score, int[] order)>();
var scores = new Dictionary<long, (string name, int total, int correct)>();

// ═══════════════════════════════════════════
//   TELEGRAM API YORDAMCHILAR
// ═══════════════════════════════════════════
async Task<JsonElement> CallApi(string method, object body)
{
    var json = JsonSerializer.Serialize(body);
    var content = new StringContent(json, Encoding.UTF8, "application/json");
    var resp = await http.PostAsync($"{API}/{method}", content);
    var text = await resp.Content.ReadAsStringAsync();
    return JsonSerializer.Deserialize<JsonElement>(text);
}

async Task SendMessage(long chatId, string text, object? markup = null)
{
    var body = new Dictionary<string, object>
    {
        ["chat_id"] = chatId,
        ["text"] = text,
        ["parse_mode"] = "Markdown"
    };
    if (markup != null) body["reply_markup"] = markup;
    await CallApi("sendMessage", body);
}

async Task EditMessage(long chatId, int msgId, string text, object? markup = null)
{
    var body = new Dictionary<string, object>
    {
        ["chat_id"] = chatId,
        ["message_id"] = msgId,
        ["text"] = text,
        ["parse_mode"] = "Markdown"
    };
    if (markup != null) body["reply_markup"] = markup;
    await CallApi("editMessageText", body);
}

async Task AnswerCallback(string cbId, string? text = null)
{
    var body = new Dictionary<string, object> { ["callback_query_id"] = cbId };
    if (text != null) body["text"] = text;
    await CallApi("answerCallbackQuery", body);
}

// Inline keyboard yasash
object Keyboard(params (string text, string data)[][] rows)
{
    var keyboard = new List<List<Dictionary<string, string>>>();
    foreach (var row in rows)
    {
        var r = new List<Dictionary<string, string>>();
        foreach (var (t, d) in row)
            r.Add(new Dictionary<string, string> { ["text"] = t, ["callback_data"] = d });
        keyboard.Add(r);
    }
    return new Dictionary<string, object> { ["inline_keyboard"] = keyboard };
}

// ═══════════════════════════════════════════
//   QUIZ LOGIKASI
// ═══════════════════════════════════════════
int[] Shuffle(int count)
{
    var arr = new int[count];
    for (int i = 0; i < count; i++) arr[i] = i;
    var rnd = new Random();
    for (int i = count - 1; i > 0; i--)
    {
        int j = rnd.Next(i + 1);
        (arr[i], arr[j]) = (arr[j], arr[i]);
    }
    return arr;
}

async Task SendQuestion(long chatId, long userId)
{
    if (!sessions.ContainsKey(userId)) return;
    var (idx, score, order) = sessions[userId];

    if (idx >= order.Length)
    {
        await EndQuiz(chatId, userId);
        return;
    }

    var qIdx = order[idx];
    var (q, opts, _) = questions[qIdx];

    var rows = new List<(string, string)[]>();
    for (int i = 0; i < opts.Length; i++)
        rows.Add(new[] { ($"{(char)('A' + i)}) {opts[i]}", $"a|{userId}|{qIdx}|{i}") });
    rows.Add(new[] { ("🚪 Chiqish", $"quit|{userId}") });

    await SendMessage(chatId,
        $"❓ *Savol {idx + 1}/{order.Length}:*\n\n{q}",
        Keyboard(rows.ToArray()));
}

async Task EndQuiz(long chatId, long userId)
{
    if (!sessions.ContainsKey(userId)) return;
    var (_, score, order) = sessions[userId];
    var total = order.Length;
    sessions.Remove(userId);

    // Natijani saqlash
    var name = scores.ContainsKey(userId) ? scores[userId].name : "Foydalanuvchi";
    if (!scores.ContainsKey(userId))
        scores[userId] = (name, 0, 0);
    var (n, oldTotal, oldCorrect) = scores[userId];
    scores[userId] = (n, oldTotal + total, oldCorrect + score);

    var pct = total > 0 ? score * 100 / total : 0;
    var medal = pct >= 80 ? "🥇" : pct >= 60 ? "🥈" : pct >= 40 ? "🥉" : "😔";
    var msg = pct >= 80 ? "Ajoyib natija! 🎉" :
                pct >= 60 ? "Yaxshi natija! 👍" :
                pct >= 40 ? "Ko'proq o'qing! 📖" : "Harakat qiling! 💪";

    await SendMessage(chatId,
        $"🏁 *Quiz tugadi!*\n\n" +
        $"{medal} Natija: *{score}/{total}*\n" +
        $"📊 Foiz: *{pct}%*\n\n{msg}",
        Keyboard(
            new[] { ("▶️ Qayta boshlash", "start"), ("🏆 Reyting", "top") }
        ));
}

// ═══════════════════════════════════════════
//   HANDLERLAR
// ═══════════════════════════════════════════
async Task HandleMessage(JsonElement msg)
{
    var chatId = msg.GetProperty("chat").GetProperty("id").GetInt64();
    var userId = msg.GetProperty("from").GetProperty("id").GetInt64();
    var text = msg.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
    var from = msg.GetProperty("from");
    var name = (from.TryGetProperty("first_name", out var fn) ? fn.GetString() : "") + " " +
                 (from.TryGetProperty("last_name", out var ln) ? ln.GetString() : "");
    name = name.Trim();
    if (string.IsNullOrEmpty(name)) name = "Foydalanuvchi";

    if (!scores.ContainsKey(userId))
        scores[userId] = (name, 0, 0);

    var cmd = text.Split('@')[0].ToLower().Trim();

    switch (cmd)
    {
        case "/start":
            await SendMessage(chatId,
                $"👋 Salom, *{name}*!\n\n" +
                "🧠 *Quiz Bot*ga xush kelibsiz!\n\n" +
                "Bilimingizni sinab ko'ring! 🚀",
                Keyboard(
                    new[] { ("▶️ Quizni boshlash", "start") },
                    new[] { ("🏆 Reyting", "top"), ("📊 Natijam", "me") }
                ));
            break;

        case "/top":
            await SendLeaderboard(chatId);
            break;

        case "/me":
            await SendMyStats(chatId, userId, name);
            break;

        default:
            await SendMessage(chatId, "❓ /start — boshlanish");
            break;
    }
}

async Task HandleCallback(JsonElement cb)
{
    var cbId = cb.GetProperty("id").GetString()!;
    var chatId = cb.GetProperty("message").GetProperty("chat").GetProperty("id").GetInt64();
    var msgId = cb.GetProperty("message").GetProperty("message_id").GetInt32();
    var userId = cb.GetProperty("from").GetProperty("id").GetInt64();
    var data = cb.TryGetProperty("data", out var d) ? d.GetString() ?? "" : "";
    var from = cb.GetProperty("from");
    var name = (from.TryGetProperty("first_name", out var fn) ? fn.GetString() : "") + " " +
                  (from.TryGetProperty("last_name", out var ln) ? ln.GetString() : "");
    name = name.Trim();
    if (string.IsNullOrEmpty(name)) name = "Foydalanuvchi";

    await AnswerCallback(cbId);

    if (!scores.ContainsKey(userId))
        scores[userId] = (name, 0, 0);

    // ── Boshlash ─────────────────────────────────────────────────
    if (data == "start")
    {
        var order = Shuffle(questions.Length);
        sessions[userId] = (0, 0, order);
        await EditMessage(chatId, msgId,
            $"✅ Quiz boshlayapmiz!\n📝 Savollar: *{questions.Length}* ta");
        await Task.Delay(600);
        await SendQuestion(chatId, userId);
        return;
    }

    // ── Reyting ──────────────────────────────────────────────────
    if (data == "top")
    {
        await SendLeaderboard(chatId);
        return;
    }

    // ── Mening natijam ────────────────────────────────────────────
    if (data == "me")
    {
        await SendMyStats(chatId, userId, name);
        return;
    }

    // ── Javob: a|userId|qIdx|ansIdx ──────────────────────────────
    if (data.StartsWith("a|"))
    {
        var parts = data.Split('|');
        var targetUser = long.Parse(parts[1]);
        var qIdx = int.Parse(parts[2]);
        var ansIdx = int.Parse(parts[3]);

        if (userId != targetUser)
        {
            await AnswerCallback(cbId, "Bu sizning savolingiz emas! 🚫");
            return;
        }

        if (!sessions.ContainsKey(userId)) return;

        var (idx, score, order) = sessions[userId];
        var (q, opts, correct) = questions[qIdx];
        var isCorrect = ansIdx == correct;
        var newScore = isCorrect ? score + 1 : score;
        sessions[userId] = (idx + 1, newScore, order);

        // Natija ko'rsatish
        var sb = new StringBuilder();
        sb.AppendLine(isCorrect ? "✅ *To'g'ri!*" : "❌ *Noto'g'ri!*");
        sb.AppendLine();
        sb.AppendLine($"*{q}*");
        sb.AppendLine();
        for (int i = 0; i < opts.Length; i++)
        {
            var icon = i == correct ? "✅" :
                       i == ansIdx && !isCorrect ? "❌" : "▫️";
            sb.AppendLine($"{icon} {(char)('A' + i)}) {opts[i]}");
        }
        sb.AppendLine();
        sb.AppendLine($"📊 Ball: *{newScore}/{idx + 1}*");

        await EditMessage(chatId, msgId, sb.ToString());
        await Task.Delay(1500);
        await SendQuestion(chatId, userId);
        return;
    }

    // ── Chiqish: quit|userId ──────────────────────────────────────
    if (data.StartsWith("quit|"))
    {
        var targetUser = long.Parse(data.Split('|')[1]);
        if (userId != targetUser) return;
        if (sessions.ContainsKey(userId))
            await EndQuiz(chatId, userId);
        return;
    }
}

async Task SendLeaderboard(long chatId)
{
    if (scores.Count == 0)
    {
        await SendMessage(chatId, "🏆 Hali hech kim o'ynamagan!\n/start — boshlash");
        return;
    }

    var sorted = new List<(string name, int correct, int total)>();
    foreach (var (_, v) in scores)
        sorted.Add(v);
    sorted.Sort((a, b) => b.correct.CompareTo(a.correct));

    var sb = new StringBuilder();
    sb.AppendLine("🏆 *Reyting:*\n");
    string[] medals = { "🥇", "🥈", "🥉" };
    for (int i = 0; i < Math.Min(10, sorted.Count); i++)
    {
        var (n, correct, total) = sorted[i];
        var pct = total > 0 ? correct * 100 / total : 0;
        var m = i < 3 ? medals[i] : $"{i + 1}.";
        sb.AppendLine($"{m} *{n}* — {correct} ball ({pct}%)");
    }

    await SendMessage(chatId, sb.ToString(),
        Keyboard(new[] { ("▶️ O'ynash", "start") }));
}

async Task SendMyStats(long chatId, long userId, string name)
{
    if (!scores.ContainsKey(userId) || scores[userId].total == 0)
    {
        await SendMessage(chatId, "📊 Hali o'ynamagansiz!\n/start — boshlash");
        return;
    }

    var (_, total, correct) = scores[userId];
    var pct = total > 0 ? correct * 100 / total : 0;

    await SendMessage(chatId,
        $"📊 *{name} — Statistika*\n\n" +
        $"⭐ To'g'ri javoblar: *{correct}*\n" +
        $"📝 Jami savollar: *{total}*\n" +
        $"🎯 To'g'rilik: *{pct}%*",
        Keyboard(
            new[] { ("▶️ O'ynash", "start"), ("🏆 Reyting", "top") }
        ));
}

// ═══════════════════════════════════════════
//   MAIN LOOP
// ═══════════════════════════════════════════
Console.WriteLine("╔══════════════════════════════════╗");
Console.WriteLine("║  🧠 Quiz Bot ishga tushdi        ║");
Console.WriteLine($"║  ❓ Savollar: {questions.Length,-20}║");
Console.WriteLine("╚══════════════════════════════════╝");
Console.WriteLine("✅ Ishlamoqda... To'xtatish: Ctrl+C\n");

var offset = 0;

while (true)
{
    try
    {
        var resp = await http.GetStringAsync(
            $"{API}/getUpdates?offset={offset}&timeout=30");
        var root = JsonSerializer.Deserialize<JsonElement>(resp);

        foreach (var update in root.GetProperty("result").EnumerateArray())
        {
            offset = update.GetProperty("update_id").GetInt32() + 1;
            try
            {
                if (update.TryGetProperty("message", out var msg))
                    _ = HandleMessage(msg);
                else if (update.TryGetProperty("callback_query", out var cb))
                    _ = HandleCallback(cb);
            }
            catch (Exception ex) { Console.WriteLine($"[ERROR] {ex.Message}"); }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[POLLING ERROR] {ex.Message}");
        await Task.Delay(3000);
    }
}
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace KeepOffline.Services;

/// <summary>
/// Kiểm thử tự động không giao diện: KeepOffline.exe --selftest
/// Chạy trên thư mục dữ liệu tạm (KEEPOFFLINE_DATA) nên không đụng ghi chú/cài đặt thật. Kết quả ghi ở %TEMP%\keepoffline-selftest.txt, mã thoát 0 = đạt hết.
/// </summary>
internal static class SelfTest
{
    private static readonly List<string> Lines = new();
    private static int _fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (!ok) _fail++;
        Lines.Add((ok ? "PASS " : "FAIL ") + name + (!ok && detail.Length > 0 ? "  -> " + detail : ""));
    }

    private static void Case(string name, Action body)
    {
        try { body(); }
        catch (Exception ex) { _fail++; Lines.Add("FAIL " + name + "  -> ngoại lệ: " + ex.GetType().Name + ": " + ex.Message); }
    }

    private static NoteItem N(string id, string title, string content = "", bool pinned = false) =>
        new() { Id = id, Title = title, Content = content, IsPinned = pinned };

    public static int Run()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "ko-selftest-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(tmp);
        Environment.SetEnvironmentVariable("KEEPOFFLINE_DATA", tmp);
        return Execute(tmp);
    }

    // Tách riêng (không inline) để AppPaths chỉ được khởi tạo SAU khi đã đặt biến môi trường
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int Execute(string tmp)
    {
        Log.Init();

        try
        {
            if (!AppPaths.BaseDir.StartsWith(tmp, StringComparison.OrdinalIgnoreCase))
            {
                Lines.Add("FAIL không chuyển được sang thư mục dữ liệu tạm, dừng để không đụng dữ liệu thật");
                _fail++;
            }
            else RunAll(tmp);
        }
        finally
        {
            string report = string.Join(Environment.NewLine, Lines) + Environment.NewLine + (_fail == 0 ? "TẤT CẢ ĐẠT" : _fail + " LỖI") + Environment.NewLine;
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "keepoffline-selftest.txt"), report, new UTF8Encoding(true)); } catch { }
            try { Directory.Delete(tmp, true); } catch { }
        }
        return _fail == 0 ? 0 : 1;
    }

    private static void RunAll(string tmp)
    {
        Case("đa ngôn ngữ", () =>
        {
            try
            {
                Loc.Init("en");
                Check("Loc: dịch Hủy → Cancel", Loc.T("Hủy") == "Cancel");
                Check("Loc: thiếu bản dịch thì trả nguyên câu gốc", Loc.T("không có trong từ điển") == "không có trong từ điển");
                Check("Loc.F điền tham số", Loc.F("Offline · {0} ghi chú", 5) == "Offline · 5 notes");
                var bad = new List<string>();
                foreach (var kv in LocEn.Map)
                {
                    int a = System.Text.RegularExpressions.Regex.Matches(kv.Key, @"(?<!\{)\{\d+").Count;
                    int b = System.Text.RegularExpressions.Regex.Matches(kv.Value, @"(?<!\{)\{\d+").Count;
                    if (string.IsNullOrWhiteSpace(kv.Value) || a != b) bad.Add(kv.Key);
                }
                Check("Loc: bản dịch đủ và khớp số tham số {n}", bad.Count == 0, string.Join(" | ", bad));
                Loc.Init("vi");
                Check("Loc: tiếng Việt giữ nguyên", Loc.T("Hủy") == "Hủy");
            }
            finally { Loc.Init("vi"); }
        });

        Case("quét ghi chú nhạy cảm", () =>
        {
            Check("nhận ra 'mật khẩu: xxx'", SecretScanner.IsSensitive(N("s1", "Wifi", "mật khẩu: Abc12345")));
            Check("nhận ra 'password = ...'", SecretScanner.IsSensitive(N("s2", "", "password = hunter22")));
            Check("nhận ra khóa kiểu sk-...", SecretScanner.IsSensitive(N("s3", "", "key sk-abcdefghijklmnop1234")));
            Check("nhận ra private key", SecretScanner.IsSensitive(N("s4", "", "-----BEGIN RSA PRIVATE KEY-----")));
            Check("nhận ra số thẻ hợp lệ (Luhn)", SecretScanner.IsSensitive(N("s5", "", "thẻ 4111 1111 1111 1111")));
            Check("không báo số thẻ sai Luhn", !SecretScanner.IsSensitive(N("s6", "", "mã 4111 1111 1111 1112")));
            Check("không báo ghi chú thường", !SecretScanner.IsSensitive(N("s7", "Mua sữa", "hôm nay nhớ mua sữa và bánh mì, mật khẩu thì không ghi ở đây")));
            Check("không báo từ chứa 'mk' bên trong từ khác", !SecretScanner.IsSensitive(N("s8", "", "đi sunmk: abcdef")));
            var del = N("s9", "", "mật khẩu: Abc12345"); del.DeletedOnKeep = true;
            Check("ghi chú đã xóa không tính", !SecretScanner.IsSensitive(del));
        });

        Case("kiểm tra bản mới / mốc lần đầu thấy", () =>
        {
            Check("ParseTag v1.2.3", UpdateChecker.ParseTag("v1.2.3") == new Version(1, 2, 3));
            Check("ParseTag 1.2.3-beta", UpdateChecker.ParseTag("1.2.3-beta") == new Version(1, 2, 3));
            Check("ParseTag '2'", UpdateChecker.ParseTag("2") == new Version(2, 0));
            Check("ParseTag rác → null", UpdateChecker.ParseTag("abc") == null && UpdateChecker.ParseTag("") == null);
            Check("bản mới hơn", UpdateChecker.Compare("v1.2.0", "", new Version(1, 1, 0, 0)).State == UpdateState.Newer);
            Check("cùng bản", UpdateChecker.Compare("v1.1.0", "", new Version(1, 1, 0, 0)).State == UpdateState.UpToDate);
            Check("tag lạ → Unavailable", UpdateChecker.Compare("nightly", "", new Version(1, 1, 0, 0)).State == UpdateState.Unavailable);

            var oldN = new List<NoteItem> { N("a", "A", "x") };
            oldN[0].FirstSeen = "T0";
            var online = new List<NoteItem> { N("a", "A", "x"), N("b", "B", "y") };
            var res = SnapshotMerge.Apply(online, oldN, true, "T9");
            Check("FirstSeen: ghi chú cũ giữ mốc", res.Single(n => n.Id == "a").FirstSeen == "T0");
            Check("FirstSeen: ghi chú mới lấy mốc hiện tại", res.Single(n => n.Id == "b").FirstSeen == "T9");
            var first = SnapshotMerge.Apply(new List<NoteItem> { N("z", "Z", "z") }, new List<NoteItem>(), true, "T9");
            Check("FirstSeen: lần sao lưu đầu không gắn mốc", first[0].FirstSeen == "");
        });

        Case("Lưu/đọc mã hóa", () =>
        {
            string p = AppPaths.NotesPath("t1");
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { N("a", "Tiêu đề Việt", "nội dung") } }, p);
            var back = NoteCryptoStorage.LoadDecrypted(p);
            Check("lưu rồi đọc lại đúng", back.Notes.Count == 1 && back.Notes[0].Title == "Tiêu đề Việt");
            Check("file không chứa chữ thường", !File.ReadAllText(p, Encoding.GetEncoding(28591)).Contains("Tiêu đề"));
        });

        Case("Chốt chặn sụt giảm", () =>
        {
            Check("10 → 6 là sụt bất thường", SnapshotMerge.IsSuspiciousDrop(10, 6));
            Check("10 → 7 chưa tính là sụt", !SnapshotMerge.IsSuspiciousDrop(10, 7));
            Check("bản cũ < 5 ghi chú không chặn", !SnapshotMerge.IsSuspiciousDrop(4, 0));
        });

        Case("Gộp snapshot / giữ ghi chú đã xóa", () =>
        {
            var imported = N("c", "nhập từ nơi khác"); imported.ImportedFrom = "TK B";
            var old = new List<NoteItem> { N("a", "A"), N("b", "B"), imported };
            var online = new List<NoteItem> { N("a", "A"), N("d", "D") };

            var keep = SnapshotMerge.Apply(online, old.Select(Clone), true, "T1");
            Check("giữ: có a,d,c và b đã xóa", keep.Count == 4 && keep.Single(n => n.Id == "b").DeletedOnKeep && keep.Single(n => n.Id == "b").DeletedAt == "T1");
            Check("giữ: ghi chú nhập không bị đánh dấu xóa", !keep.Single(n => n.Id == "c").DeletedOnKeep);

            var drop = SnapshotMerge.Apply(online, old.Select(Clone), false, "T1");
            Check("không giữ: b biến mất", drop.Count == 3 && drop.All(n => n.Id != "b"));

            var back = SnapshotMerge.Apply(new List<NoteItem> { N("a", "A"), N("b", "B") }, keep, true, "T2");
            Check("b xuất hiện lại online thì hết 'đã xóa'", !back.Single(n => n.Id == "b").DeletedOnKeep && back.Count(n => n.Id == "b") == 1);
            Check("ngày xóa cũ được giữ nguyên", keep.Single(n => n.Id == "b").DeletedAt == "T1");
            Check("ActiveCount không tính đã xóa/nhập", SnapshotMerge.ActiveCount(keep) == 2);
        });

        Case("Khôi phục ghi chú đã xóa", () =>
        {
            string p = AppPaths.NotesPath("t2");
            var gone = N("x", "bị xóa"); gone.DeletedOnKeep = true; gone.DeletedAt = "T";
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { gone } }, p);
            Check("Restore trả về 1", NoteTransfer.Restore("t2", "x") == 1);
            var n = NoteCryptoStorage.LoadDecrypted(p).Notes.Single();
            Check("hết đã xóa và có nguồn 'khôi phục'", !n.DeletedOnKeep && n.ImportedFrom == "khôi phục");
            var again = SnapshotMerge.Apply(new List<NoteItem>(), new[] { n }, true, "T3");
            Check("sau khôi phục, snapshot tiếp theo giữ lại như ghi chú thường", again.Count == 1 && !again[0].DeletedOnKeep);
        });

        Case("Đồng bộ nhanh A→B (gộp)", () =>
        {
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { N("1", "một"), N("2", "hai") } }, AppPaths.NotesPath("A"));
            var a = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath("A")).Notes;
            var first = NoteTransfer.Merge("B", a, "A");
            var second = NoteTransfer.Merge("B", a, "A");
            Check("lần 1 thêm 2", first.added == 2 && first.skipped == 0);
            Check("lần 2 bỏ qua 2 (không trùng)", second.added == 0 && second.skipped == 2);
            Check("đích gắn nguồn", NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath("B")).Notes.All(n => n.ImportedFrom == "A"));
        });

        Case("Đồng bộ hai chiều (hợp nhất)", () =>
        {
            var A = new List<NoteItem> { N("1", "chung", "x"), N("2", "chỉ ở A", "a"), N("5", "Báo cáo", "bản A") };
            var B = new List<NoteItem> { N("1", "chung", "x"), N("3", "chỉ ở B", "b"), N("9", "Chung", "  X "), N("6", "Báo cáo", "bản B") };
            var gone = N("4", "đã xóa ở B", "z"); gone.DeletedOnKeep = true; B.Add(gone);
            var plan = NoteTransfer.PlanMirror(A, B);
            Check("A→B chỉ gồm ghi chú chưa có (2 và 5)", plan.ToB.Select(n => n.Id).OrderBy(x => x).SequenceEqual(new[] { "2", "5" }));
            Check("B→A chỉ gồm 3 và 6 (9 trùng nội dung với 1 nên bỏ)", plan.ToA.Select(n => n.Id).OrderBy(x => x).SequenceEqual(new[] { "3", "6" }));
            Check("ghi chú đã xóa không được hồi sinh", plan.ToA.All(n => n.Id != "4"));
            Check("phát hiện 1 xung đột trùng tiêu đề", plan.Conflicts == 1, "conflicts=" + plan.Conflicts);
            var again = NoteTransfer.PlanMirror(A.Concat(plan.ToA).ToList(), B.Concat(plan.ToB).ToList());
            Check("sau khi chép, đồng bộ lại không còn gì", again.ToA.Count == 0 && again.ToB.Count == 0);
        });

        Case("ảnh đính kèm", () =>
        {
            byte[] big;
            using (var bmp = new System.Drawing.Bitmap(2000, 1200))
            {
                var rnd = new Random(1);
                for (int y = 0; y < bmp.Height; y += 4) for (int x = 0; x < bmp.Width; x += 4) bmp.SetPixel(x, y, System.Drawing.Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256)));
                using var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); big = ms.ToArray();
            }
            var att = ImageFetcher.Shrink(big, "image/png", "https://x/y");
            Check("ảnh lớn được thu nhỏ về JPEG", att != null && att.Mime == "image/jpeg" && att.Data.Length < big.Length);
            using (var back = System.Drawing.Image.FromStream(new MemoryStream(Convert.FromBase64String(att!.Data))))
                Check("cạnh dài ≤ 900px", Math.Max(back.Width, back.Height) <= 900, back.Width + "x" + back.Height);
            Check("dữ liệu rác → null", ImageFetcher.Shrink(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }.Concat(new byte[200_000]).ToArray(), "image/png", "u") == null);
            Check("ảnh nhỏ giữ nguyên", ImageFetcher.Shrink(new byte[] { 1, 2, 3 }, "image/gif", "u")?.Data == Convert.ToBase64String(new byte[] { 1, 2, 3 }));
            Check("đoán mime JPEG", ImageFetcher.GuessMime(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }) == "image/jpeg");

            var n = N("img1", "Có ảnh", "mô tả"); n.ImageUrls.Add("https://x/y"); n.Images.Add(att);
            string p = AppPaths.NotesPath("imgacc");
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { n } }, p);
            var rt = NoteCryptoStorage.LoadDecrypted(p).Notes[0];
            Check("ảnh lưu mã hóa rồi đọc lại", rt.Images.Count == 1 && rt.Images[0].Data == att.Data && rt.ImageUrls[0] == "https://x/y");
            var merged = SnapshotMerge.Apply(new List<NoteItem>(), new List<NoteItem> { rt }, true, "T");
            Check("ghi chú đã xóa vẫn giữ ảnh", merged.Count == 1 && merged[0].Images.Count == 1);
            string html = OfflinePageBuilder.BuildHtml(new NotesSnapshot { Notes = { rt } }, "light");
            Check("trang offline hiển thị ảnh", html.Contains("class=\"imgs\"") && html.Contains("data:image/jpeg;base64,"));
            var (added, _) = NoteTransfer.Merge("imgacc2", new[] { rt }, "A");
            Check("chép sang tài khoản khác kèm ảnh", added == 1 && NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath("imgacc2")).Notes[0].Images.Count == 1);
        });

        Case("giới thiệu / báo lỗi", () =>
        {
            string u = UI.AboutDialog.ReportUrl();
            Check("link báo lỗi trỏ về issues của repo", u.StartsWith("https://github.com/" + UpdateChecker.Repo + "/issues/new?"));
            Check("link báo lỗi có phiên bản, không có dữ liệu riêng", u.Contains(Uri.EscapeDataString(UpdateChecker.Current.ToString(3))) && u.Length < 1500);
            using (var d = new UI.AboutDialog()) Check("dựng được hộp thoại Giới thiệu", d.Controls.Count > 0);
        });
        Case("tự cập nhật", () =>
        {
            Check("chỉ tin file của repo này", Updater.IsTrustedAsset("https://github.com/" + UpdateChecker.Repo + "/releases/download/v1/x.zip")
                && !Updater.IsTrustedAsset("https://evil.example.com/x.zip") && !Updater.IsTrustedAsset("http://github.com/" + UpdateChecker.Repo + "/releases/download/v1/x.zip") && !Updater.IsTrustedAsset(""));
            var rel = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(
                "{\"assets\":[{\"name\":\"a.txt\",\"browser_download_url\":\"https://github.com/" + UpdateChecker.Repo + "/releases/download/v1/a.txt\"},{\"name\":\"K.zip\",\"browser_download_url\":\"https://github.com/" + UpdateChecker.Repo + "/releases/download/v1/K.zip\"}]}");
            Check("chọn đúng file zip", UpdateChecker.PickAsset(rel).EndsWith("/K.zip"));
            var bad = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"assets\":[{\"name\":\"K.zip\",\"browser_download_url\":\"https://evil.example.com/K.zip\"}]}");
            Check("bỏ zip từ nguồn lạ", UpdateChecker.PickAsset(bad) == "");

            string script = Updater.BuildScript(1234, @"C:\t\staged", @"C:\Apps\Keep Offline", @"C:\t\backup", "KeepOffline.exe");
            Check("script chờ đúng PID, sao lưu, chép, khôi phục khi lỗi, mở lại",
                script.Contains("PID eq 1234") && script.Contains("xcopy \"C:\\Apps\\Keep Offline\\*\" \"C:\\t\\backup\\\"") && script.Contains("robocopy \"C:\\t\\staged\" \"C:\\Apps\\Keep Offline\"")
                && script.Contains("if errorlevel 8") && script.Contains("start \"\" \"C:\\Apps\\Keep Offline\\KeepOffline.exe\""));

            string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            string src = Path.Combine(tmp, "pkg-src"); Directory.CreateDirectory(Path.Combine(src, "KeepOffline"));
            File.Copy(exe, Path.Combine(src, "KeepOffline", "KeepOffline.exe"), true);
            string zip = Path.Combine(tmp, "pkg.zip");
            System.IO.Compression.ZipFile.CreateFromDirectory(src, zip);
            string dir = Updater.Stage(zip, Path.Combine(tmp, "pkg-out"), new Version(0, 0, 1));
            Check("giải nén gói và tìm thấy exe trong thư mục con", File.Exists(Path.Combine(dir, "KeepOffline.exe")));
            bool threw = false;
            try { Updater.Stage(zip, Path.Combine(tmp, "pkg-out2"), new Version(99, 0, 0)); } catch (InvalidDataException) { threw = true; }
            Check("gói không mới hơn thì bị từ chối", threw);
            string empty = Path.Combine(tmp, "empty.zip");
            Directory.CreateDirectory(Path.Combine(tmp, "emp")); File.WriteAllText(Path.Combine(tmp, "emp", "a.txt"), "x");
            System.IO.Compression.ZipFile.CreateFromDirectory(Path.Combine(tmp, "emp"), empty);
            threw = false;
            try { Updater.Stage(empty, Path.Combine(tmp, "pkg-out3"), new Version(0, 0, 1)); } catch (InvalidDataException) { threw = true; }
            Check("gói thiếu KeepOffline.exe thì bị từ chối", threw);
            Check("ghi chú Markdown được làm gọn", UI.UpdateDialog.Clean("## What's Changed\n* feat: **abc** by @x\n").Contains("• feat: abc by @x") && !UI.UpdateDialog.Clean("## T").StartsWith("#"));
            Check("ghi chú rỗng có chữ thay thế", UI.UpdateDialog.Clean("  ").Length > 5);
            Check("thư mục tạm ghi được, thư mục lạ không", Updater.CanWrite(tmp) && !Updater.CanWrite(Path.Combine(tmp, "khong-ton-tai")));
        });

        Case("Lịch sử bản sao lưu", () =>
        {
            string p = AppPaths.NotesPath("h1");
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { N("1", "a"), N("2", "b"), N("3", "c") } }, p);
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { N("1", "a"), N("2", "b") } }, p);   // giảm → luôn lưu bản cũ
            string dir = NoteCryptoStorage.HistoryDir(p);
            int c1 = Directory.Exists(dir) ? Directory.GetFiles(dir).Length : 0;
            Check("giảm số ghi chú thì lưu bản cũ", c1 == 1);
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { N("1", "a"), N("2", "b"), N("4", "d") } }, p); // tăng, trong 5 phút → giãn
            int c2 = Directory.GetFiles(dir).Length;
            Check("thay đổi tăng trong 5 phút bị giãn (không thêm bản)", c2 == 1, "c2=" + c2);
            NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { Notes = { N("1", "a"), N("2", "b"), N("4", "d") } }, p);   // y hệt
            Check("không đổi thì không lưu bản", Directory.GetFiles(dir).Length == c2);
            var hist = NoteCryptoStorage.LoadDecrypted(Directory.GetFiles(dir).First());
            var cur = NoteCryptoStorage.LoadDecrypted(p).Notes.Select(n => n.Id).ToHashSet();
            Check("bản lịch sử còn ghi chú đang thiếu (id 3)", hist.Notes.Any(n => n.Id == "3" && !cur.Contains("3")));
            var (added, _) = NoteTransfer.Merge("h1", hist.Notes.Where(n => !cur.Contains(n.Id)), "Lịch sử");
            Check("khôi phục ghi chú thiếu từ lịch sử", added == 1 && NoteCryptoStorage.LoadDecrypted(p).Notes.Any(n => n.Id == "3"));
        });

        Case("Tìm kiếm không dấu", () =>
        {
            Check("Fold bỏ dấu và đ", UI.SearchForm.Fold("Điện Thoại Đỏ").Contains("dien thoai do"));
            Check("tìm 'dien thoai' khớp 'Điện thoại'", UI.SearchForm.Fold("Số điện thoại mẹ").Contains(UI.SearchForm.Fold("dien thoai")));
        });

        Case("Xuất Markdown/JSON", () =>
        {
            var chk = N("m", "Danh sách", pinned: true); chk.Labels.Add("việc"); chk.Checklist.Add(new ChecklistEntry { Text = "xong", Checked = true }); chk.Checklist.Add(new ChecklistEntry { Text = "chưa" });
            var del = N("d", "Đã xóa rồi"); del.DeletedOnKeep = true; del.DeletedAt = "T";
            string md = NoteExport.ToMarkdown("TK", new[] { chk, del });
            Check("md có checklist [x] và [ ]", md.Contains("- [x] xong") && md.Contains("- [ ] chưa"));
            Check("md có nhãn và ghim", md.Contains("`việc`") && md.Contains("📌"));
            Check("md có mục đã xóa", md.Contains("Đã xóa / bản cũ trên Keep"));
            var parsed = new JavaScriptSerializer().DeserializeObject(NoteExport.ToJson(new[] { chk }));
            Check("json hợp lệ", parsed is Dictionary<string, object> d && d.ContainsKey("Notes"));

            string blocker = Path.Combine(tmp, "khongghiduoc");
            Directory.CreateDirectory(blocker);
            string badPath = Path.Combine(blocker, "x:y", "out.md");   // ký tự không hợp lệ: ép lỗi để thử dự phòng
            string used = NoteExport.WriteWithFallback(badPath, "# test");
            Check("ghi lỗi thì dự phòng sang Documents", used != badPath && File.Exists(used));
            try { File.Delete(used); } catch { }
        });

        Case("Gói .keepoffline", () =>
        {
            string f = Path.Combine(tmp, "t.keepoffline");
            NotePackage.Write(f, "mk123", "TK", new[] { N("1", "bí mật") });
            Check("đúng mật khẩu đọc được", NotePackage.Read(f, "mk123").Notes.Single().Title == "bí mật");
            bool failed = false;
            try { NotePackage.Read(f, "sai"); } catch { failed = true; }
            Check("sai mật khẩu bị từ chối", failed);
        });

        Case("Sao lưu tự động + dự phòng", () =>
        {
            var s = new AppSettings { Accounts = new List<Account> { new() { Id = "A", Name = "TK A" }, new() { Id = "B", Name = "TK B" } }, BackupHours = 1 };
            AutoBackup.SetPassword(s, "pw!");
            Check("đọc lại mật khẩu DPAPI", AutoBackup.GetPassword(s) == "pw!");
            Check("chưa sao lưu lần nào thì đến hạn", AutoBackup.IsDue(s));
            s.BackupDir = Path.Combine(tmp, "bk");
            var r = AutoBackup.Run(s);
            Check("tạo 2 gói .keepoffline", r.files == 2 && Directory.GetFiles(s.BackupDir, "*.keepoffline").Length == 2 && r.warning == null);
            Check("gói mở được bằng mật khẩu", NotePackage.Read(Directory.GetFiles(s.BackupDir, "*.keepoffline")[0], "pw!").Notes.Count > 0);
            Check("vừa sao lưu xong thì chưa đến hạn", !AutoBackup.IsDue(s));

            string blocker = Path.Combine(tmp, "tep"); File.WriteAllText(blocker, "x");
            s.BackupDir = Path.Combine(blocker, "con");   // cha là một tệp → không tạo được thư mục
            var r2 = AutoBackup.Run(s);
            Check("thư mục lỗi → dùng thư mục mặc định + cảnh báo", r2.warning != null && r2.dir == AutoBackup.DefaultDir && r2.files == 2);

            s.BackupDir = Path.Combine(tmp, "bk2"); s.BackupPasswordProtected = "";
            var r3 = AutoBackup.Run(s);
            Check("không có mật khẩu → bản DPAPI + cảnh báo", r3.warning != null && Directory.GetFiles(s.BackupDir, "*.enc.json").Length == 2);
        });

        Case("Trang Offline (lọc, đã xóa)", () =>
        {
            var del = N("d", "xóa rồi"); del.DeletedOnKeep = true;
            var lab = N("l", "có nhãn"); lab.Labels.Add("việc"); lab.Color = "rgb(119, 23, 46)";
            string html = OfflinePageBuilder.BuildHtml(new NotesSnapshot { Notes = { lab, N("p", "ghim", pinned: true), del } }, "dark");
            Check("có thanh lọc nhãn/ghim/màu/đã xóa", html.Contains("data-t=\"label\"") && html.Contains("data-t=\"pinned\"") && html.Contains("data-t=\"color\"") && html.Contains("data-t=\"deleted\""));
            Check("thẻ đã xóa có nút Khôi phục và Lên Keep", html.Contains("restoreNote(this)") && html.Contains("pushBack(this)") && html.Contains("data-deleted=\"1\""));
            Check("ô tìm ghi số ghi chú còn hiệu lực (2)", html.Contains("Tìm trong 2 ghi chú"));
            if (Environment.GetEnvironmentVariable("KO_DUMP") == "1")   // xuất trang mẫu để xem bằng mắt
            {
                var chk = N("c", "Việc cần làm", pinned: true); chk.Checklist.Add(new ChecklistEntry { Text = "đã xong", Checked = true }); chk.Checklist.Add(new ChecklistEntry { Text = "chưa xong" });
                var gone = N("g", "Ghi chú đã bị xóa trên Keep", "nội dung cũ"); gone.DeletedOnKeep = true; gone.DeletedAt = "2026-12-11 19:00:00";
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "ko-offline-sample.html"), OfflinePageBuilder.BuildHtml(new NotesSnapshot { LastSyncedUtc = "2026-12-11 19:00:00", Notes = { lab, chk, N("x", "thường", "abc"), gone, new NoteItem { Id = "m", Title = "Mật khẩu wifi", Content = "mật khẩu: Abc12345 và Việt Nam", FirstSeen = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") } } }, "dark"), new UTF8Encoding(false));
            }
            string empty = OfflinePageBuilder.BuildHtml(new NotesSnapshot());
            Check("bản rỗng dựng được", empty.Contains("Chưa có bản sao lưu"));
        });

        Case("Khóa app", () =>
        {
            var s = new AppSettings();
            AppLock.SetPassword(s, "kh0a");
            Check("đúng mật khẩu mở được, sai thì không", AppLock.Verify(s, "kh0a") && !AppLock.Verify(s, "sai") && AppLock.IsEnabled(s));
            AppLock.Clear(s);
            Check("tắt khóa", !AppLock.IsEnabled(s));
        });

        Case("Khởi động cùng Windows (Registry, có hoàn tác)", () =>
        {
            if (StartupManager.IsEnabled()) { Lines.Add("SKIP khởi động cùng Windows: đang bật thật, không thử để khỏi đổi cấu hình của bạn"); return; }
            string how = StartupManager.Set(true);
            bool on = StartupManager.IsEnabled();
            StartupManager.Set(false);
            Check("bật được (" + how + ") và tắt sạch", on && !StartupManager.IsEnabled());
        });
    }

    private static NoteItem Clone(NoteItem n) => new()
    {
        Id = n.Id, Title = n.Title, Content = n.Content, Color = n.Color, IsPinned = n.IsPinned, ImportedFrom = n.ImportedFrom,
        DeletedOnKeep = n.DeletedOnKeep, DeletedAt = n.DeletedAt, Labels = n.Labels.ToList(),
        Checklist = n.Checklist.Select(c => new ChecklistEntry { Text = c.Text, Checked = c.Checked }).ToList()
    };
}

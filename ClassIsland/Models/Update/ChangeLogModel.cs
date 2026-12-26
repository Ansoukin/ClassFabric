using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ClassIsland.Assets.Localization.Services.Update;

namespace ClassIsland.Models.Update;

/// <summary>
/// 结构化更新日志文档模型。正源为 doc/ChangeLogs 下各版本的 App.md，
/// 由 Parser 逐行解析为强类型结构，供 ChangelogPanel 原生渲染，
/// 不再依赖 Markdown 渲染控件直出。
/// </summary>
public class ChangeLogDocument
{
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";

    /// <summary>对应 GitHub/GitCode Release 的准确 Tag 名称（如 2.1.1.6-rc.1），用于页脚直达链接。</summary>
    public string ReleaseTag { get; set; } = "";

    public DateTime? Date { get; set; }
    public string Lead { get; set; } = "";
    public string Author { get; set; } = "";
    public List<ChangeLogNotice> Notices { get; set; } = [];
    public List<ChangeLogSection> Sections { get; set; } = [];

    /// <summary>版本头元信息（日期、发布者、标签）是否至少有一项可展示。</summary>
    public bool HasMeta => Date != null || !string.IsNullOrEmpty(Author) || !string.IsNullOrEmpty(Tag);

    /// <summary>骨架屏数据源：面板打开瞬间先显示占位骨架，正文解析就位后宿主换上真文档。</summary>
    public static ChangeLogDocument Skeleton => new()
    {
        Version = "……",
        Notices =
        [
            new ChangeLogNotice { Kind = ChangeLogNoticeKind.Note, Text = Localization.ChangeLogLoadingNotice }
        ],
        Sections =
        [
            new ChangeLogSection
            {
                Title = Localization.ChangeLogLoadingSection,
                Items = Enumerable.Range(0, 4).Select(_ => new ChangeLogItem
                {
                    Kind = ChangeLogItemKind.Change,
                    Text = "…………………………",
                    Links = []
                }).ToList()
            }
        ]
    };

    /// <summary>加载失败或离线无缓存时的占位文档：给出清晰的普通用户提示，不暴露技术细节。</summary>
    public static ChangeLogDocument CreateUnavailable(string title, string message) => new()
    {
        Version = title,
        Notices =
        [
            new ChangeLogNotice { Kind = ChangeLogNoticeKind.Warning, Text = message }
        ]
    };
}

/// <summary>
/// 版本头部下方的通知块（GitHub 风格 [!WARNING]/[!IMPORTANT]/[!CAUTION]/[!NOTE] 引用块）。
/// </summary>
public class ChangeLogNotice
{
    public ChangeLogNoticeKind Kind { get; set; } = ChangeLogNoticeKind.Note;
    public string Text { get; set; } = "";
    public List<ChangeLogLink> Links { get; set; } = [];
}

public enum ChangeLogNoticeKind
{
    Note,
    Warning,
    Important,
    Caution
}

/// <summary>
/// 二级分节（## 🚀 新增功能与优化），Emoji 与标题分离存储便于面板排版。
/// </summary>
public class ChangeLogSection
{
    public string Title { get; set; } = "";
    public string Emoji { get; set; } = "";
    public List<ChangeLogItem> Items { get; set; } = [];

    public bool IsSectionNew => Title.Contains('新') || Title.Contains('增');
    public bool IsSectionFix => Title.Contains('修') || Title.Contains("Bug", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 单条更新日志条目。来源形如
/// - 【域】描述（[hash](commitUrl)）by [**@作者**](profileUrl)
/// 域缺失时为空串；IsUpstream 标记来自上游仓库的 issue 引用。
/// </summary>
public class ChangeLogItem
{
    public ChangeLogItemKind Kind { get; set; } = ChangeLogItemKind.Change;
    public string Domain { get; set; } = "";
    public string Text { get; set; } = "";
    public List<ChangeLogLink> Links { get; set; } = [];
    public string AuthorName { get; set; } = "";
    public string AuthorUrl { get; set; } = "";
    public bool IsUpstream { get; set; }

    /// <summary>
    /// 三级子分节（### 标题行）并入分节条目列表时置位，面板按子标题样式渲染而非普通条目。
    /// </summary>
    public bool IsHeader { get; set; }

    /// <summary>署名显示文本（by @作者），面板直接绑定；无署名时为空串。</summary>
    public string AuthorDisplay => string.IsNullOrEmpty(AuthorName) ? "" : $"by @{AuthorName}";

    /// <summary>条目下方是否需要渲染次级元信息行（链接徽章、上游标记或署名），域标签已前置到首行。</summary>
    public bool HasSecondaryMeta => !IsHeader && (Links.Count > 0 || IsUpstream || !string.IsNullOrEmpty(AuthorName));

    public bool IsKindNew => Kind == ChangeLogItemKind.New;
    public bool IsKindOptimization => Kind == ChangeLogItemKind.Optimization;
    public bool IsKindFix => Kind == ChangeLogItemKind.Fix;
}

public enum ChangeLogItemKind
{
    New,
    Optimization,
    Fix,
    Change
}

/// <summary>
/// 条目/通知块内出现的链接。
/// </summary>
public class ChangeLogLink
{
    public ChangeLogLinkKind Kind { get; set; } = ChangeLogLinkKind.Plain;
    public string Text { get; set; } = "";
    public string Url { get; set; } = "";
}

public enum ChangeLogLinkKind
{
    Plain,
    Commit,
    Issue,
    Author
}

public static partial class ChangeLogParser
{
    // 行内链接：[文本](url)——全角/半角外括号由手写流程处理，这里只匹配链接本体
    [GeneratedRegex(@"\[(?<text>[^\]]+)\]\((?<url>[^)]+)\)")]
    private static partial Regex InlineLinkRegex();

    // 旧式双括号引用：(([#12](url)))——上游仓库 issue，替换占位符后为真实链接
    [GeneratedRegex(@"\(\(\[(?<text>[^\]]+)\]\((?<url>[^)]+)\)\)\)")]
    private static partial Regex UpstreamLinkRegex();

    // 通知块标记行
    // GitHub 通知块标记：大小写不敏感（2.1.0.1 正源为 "[!important]" 小写变体），行首 ">" 可选
    [GeneratedRegex(@"^>?\s*\[!(?<kind>WARNING|IMPORTANT|CAUTION|NOTE)\]", RegexOptions.IgnoreCase)]
    private static partial Regex NoticeMarkerRegex();

    // by @作者（可能带链接）：@name 或 [**@name**](url)
    [GeneratedRegex(@"^\[?\*?\*?@?(?<name>[^\]\s(]+?)\*?\*?\]?(?:\((?<url>[^)]*)\))?$")]
    private static partial Regex AuthorRegex();

    // 链接 markdown 形式：句中出现的替换为其可见文本，避免破坏句子
    [GeneratedRegex(@"\[(?<t>[^\]]*)\]\([^)]*\)")]
    private static partial Regex LinkStripRegex();

    // 行尾链接组：（[hash](u)）或（[hash](u)、[hash](u)）——整组移除，链接已入 Links
    [GeneratedRegex(@"[（(](?:\[[^\]]*\]\([^)]*\)|[、,]|[\s])+[）)]\s*$")]
    private static partial Regex EndLinksRegex();

    // 链接移除后残留的空括号
    [GeneratedRegex(@"[（(][、,\s]*[）)]")]

    private static partial Regex EmptyParenRegex();

    // 作者主页链接：github.com/<用户名>（无更深路径）
    [GeneratedRegex(@"^https?://github\.com/[^/]+/?$")]
    private static partial Regex AuthorUrlRegex();

    // 纯 commit hash 括号：（8cf88d7）——出处已由 Links 徽章渲染，正文清掉；
    // 括号内含其他文字（如「（随 01b5c9c 修复）」）不匹配，保留句子成分
    [GeneratedRegex(@"[（(][0-9a-fA-F]{7,12}[）)]")]
    private static partial Regex HashParenRegex();

    /// <summary>
    /// 将正源 App.md 或索引摘要 markdown 解析为结构化文档。
    /// 解析策略：逐行状态机。通知块以 [!XXX] 标记行开始，到非 "> " 行结束；
    /// ## 分节（Emoji 与标题空格分隔）；- 条目行；其他行并入上一元素或忽略。
    /// </summary>
    public static ChangeLogDocument Parse(string markdown)
    {
        var doc = new ChangeLogDocument();
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return doc;
        }

        ChangeLogNotice? currentNotice = null;
        foreach (var rawLine in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.TrimEnd();
            if (line.Length == 0)
            {
                currentNotice = null;
                continue;
            }

            // 一级标题：版本头
            if (line.StartsWith("# ") && !line.StartsWith("## ") && !line.StartsWith("### "))
            {
                doc.Version = line[2..].Trim();
                currentNotice = null;
                continue;
            }

            // 通知块标记行
            var noticeMarker = NoticeMarkerRegex().Match(line);
            if (noticeMarker.Success)
            {
                currentNotice = new ChangeLogNotice
                {
                    Kind = ParseNoticeKind(noticeMarker.Groups["kind"].Value)
                };
                doc.Notices.Add(currentNotice);
                continue;
            }

            // 通知块内容行："> " 前缀或裸 ">" 空行（2.1.0.1 存在小写标记变体，标记正则已放宽；
            // 裸 ">" 长度为 1，Substring 起点 2 会越界，按空行追加）
            if (currentNotice != null && (line.StartsWith("> ") || line == ">"))
            {
                AppendNoticeText(currentNotice, line.Length > 2 ? line[2..] : "");
                continue;
            }

            // 二级分节
            if (line.StartsWith("## "))
            {
                var title = line[3..].Trim();
                var emoji = "";
                var spaceIndex = title.IndexOf(' ');
                if (spaceIndex > 0 && title[..spaceIndex].Length <= 4 && !char.IsAsciiLetterOrDigit(title[0]))
                {
                    emoji = title[..spaceIndex];
                    title = title[(spaceIndex + 1)..].Trim();
                }

                doc.Sections.Add(new ChangeLogSection { Title = title, Emoji = emoji });
                currentNotice = null;
                continue;
            }

            // 三级子分节：按 GM 裁决不再开小灶——直接丢弃标题行，条目提升进所属二级分节
            if (line.StartsWith("### "))
            {
                currentNotice = null;
                continue;
            }

            // 条目行
            if (line.StartsWith("- "))
            {
                var section = doc.Sections.Count > 0 ? doc.Sections[^1] : null;
                if (section == null)
                {
                    continue;
                }

                section.Items.Add(ParseItem(line[2..], section));
                currentNotice = null;
                continue;
            }

            // 普通文本行：作为导语或分节说明并入
            if (doc.Sections.Count == 0 && doc.Notices.Count == 0)
            {
                doc.Lead = doc.Lead.Length == 0 ? line : doc.Lead + "\n" + line;
            }
        }

        return doc;
    }

    private static ChangeLogNoticeKind ParseNoticeKind(string kind) => kind switch
    {
        "WARNING" => ChangeLogNoticeKind.Warning,
        "IMPORTANT" => ChangeLogNoticeKind.Important,
        "CAUTION" => ChangeLogNoticeKind.Caution,
        _ => ChangeLogNoticeKind.Note
    };

    private static void AppendNoticeText(ChangeLogNotice notice, string text)
    {
        var isFirst = notice.Text.Length == 0;
        notice.Text = isFirst ? text : notice.Text + " " + text;
        foreach (var link in ExtractLinks(text, ""))
        {
            notice.Links.Add(link);
        }
    }

    private static ChangeLogItem ParseItem(string content, ChangeLogSection section)
    {
        var item = new ChangeLogItem();
        var text = content;

        // 域标签：【域】
        if (text.StartsWith('【'))
        {
            var close = text.IndexOf('】');
            if (close > 0)
            {
                item.Domain = text[1..close];
                text = text[(close + 1)..].TrimStart();
            }
        }

        // by @作者：锚定 "by ["（带链接署名）或 "by @"（裸署名），源文里全角括号后可能无空格
        var byIndex = text.LastIndexOf("by [", StringComparison.Ordinal);
        if (byIndex < 0)
        {
            byIndex = text.LastIndexOf("by @", StringComparison.Ordinal);
        }

        if (byIndex >= 0)
        {
            var authorSeg = text[(byIndex + 3)..].Trim();
            text = text[..byIndex].TrimEnd();
            var authorMatch = AuthorRegex().Match(authorSeg);
            if (authorMatch.Success)
            {
                item.AuthorName = authorMatch.Groups["name"].Value.Trim('*', '@', ' ');
                item.AuthorUrl = authorMatch.Groups["url"].Value;
                if (item.AuthorName.Length > 0)
                {
                    item.Links.Add(new ChangeLogLink
                    {
                        Kind = ChangeLogLinkKind.Author,
                        Text = "@" + item.AuthorName,
                        Url = item.AuthorUrl
                    });
                }
            }
        }

        // 旧式上游引用：(([#n](url)))——先记链接，正文替换为 [文本] 去壳
        foreach (Match m in UpstreamLinkRegex().Matches(text))
        {
            item.IsUpstream = true;
            item.Links.Add(new ChangeLogLink
            {
                Kind = ChangeLogLinkKind.Issue,
                Text = m.Groups["text"].Value,
                Url = m.Groups["url"].Value
            });
        }

        item.Links.InsertRange(0, ExtractLinks(text, section.Title));

        // 作者链接不进徽章列表——署名由 AuthorDisplay/AuthorUrl 专行渲染，避免两处重复
        item.Links.RemoveAll(l => l.Kind == ChangeLogLinkKind.Author);

        // 清理正文：行尾链接组整组移除，句中链接保留可见文本，最后清残留空括号
        text = EndLinksRegex().Replace(text, "").TrimEnd();
        text = LinkStripRegex().Replace(text, "${t}");
        text = EmptyParenRegex().Replace(text, "").TrimEnd();
        text = HashParenRegex().Replace(text, "").TrimEnd();
        text = text.Replace("((", "").Replace("))", "");
        text = text.TrimEnd('、', ',', '，');

        item.Text = text.Trim();
        item.Kind = InferKind(section.Title, item.Text);
        return item;
    }

    private static ChangeLogItemKind InferKind(string sectionTitle, string text)
    {
        if (sectionTitle.Contains("修复"))
        {
            return ChangeLogItemKind.Fix;
        }

        if (sectionTitle.Contains("其它") || sectionTitle.Contains("其他"))
        {
            return ChangeLogItemKind.Change;
        }

        // 新增功能与优化分节下：按描述前缀细分优化类
        if (text.StartsWith("优化") || text.StartsWith("重构") || text.StartsWith("升级") ||
            text.StartsWith("改进") || text.StartsWith("调整"))
        {
            return ChangeLogItemKind.Optimization;
        }

        return ChangeLogItemKind.New;
    }

    private static List<ChangeLogLink> ExtractLinks(string source, string sectionTitle)
    {
        var links = new List<ChangeLogLink>();
        var sectionKind = sectionTitle.Contains("修复") ? ChangeLogLinkKind.Issue : ChangeLogLinkKind.Commit;
        foreach (Match m in InlineLinkRegex().Matches(source))
        {
            var url = m.Groups["url"].Value;
            var linkKind = sectionKind;
            if (url.Contains("/commit/"))
            {
                linkKind = ChangeLogLinkKind.Commit;
            }
            else if (url.Contains("/issues/") || url.Contains("/pull/"))
            {
                linkKind = ChangeLogLinkKind.Issue;
            }
            else if (AuthorUrlRegex().IsMatch(url))
            {
                linkKind = ChangeLogLinkKind.Author;
            }
            else if (url.Contains("github.com/") && url.Contains('@'))
            {
                linkKind = ChangeLogLinkKind.Author;
            }

            links.Add(new ChangeLogLink
            {
                Kind = linkKind,
                Text = m.Groups["text"].Value,
                Url = url
            });
        }

        return links;
    }
}

/// <summary>
/// 历史版本列表条目，来源于远端更新源（GitHub / GitCode Releases）发行记录。
/// </summary>
public class ChangelogVersionInfo
{
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Date { get; set; } = "";

    /// <summary>版本唯一标识（对应远端 Release 的 tag_name），供面板切换选中回调。</summary>
    public string File { get; set; } = "";

    public string Lead { get; set; } = "";

    /// <summary>发布者（如 GitHub / GitCode release author），文档头日期右侧展示。</summary>
    public string Author { get; set; } = "";

    /// <summary>对应远端 Release 的原始 tag 名称，用于页脚跳转完整发布说明。</summary>
    [JsonIgnore]
    public string ReleaseTag { get; set; } = "";

    /// <summary>远端 Release 的原始 Markdown 正文，切换版本时直接本地解析，无需二次请求。</summary>
    [JsonIgnore]
    public string Body { get; set; } = "";

    /// <summary>侧栏「当前版本」徽章：宿主加载列表时按 AppBase.AppVersion 回填。</summary>
    [JsonIgnore]
    public bool IsCurrent { get; set; }
}

using System;

using Terraria.ModLoader;

namespace Luxcinder.Common.Protection;

/// <summary>
/// 反编译友好问候（2026-11-16）。
/// 本类**故意**保留明文与可读命名（混淆排除名单里），就是给 ILSpy/dnSpy 的访客准备的门厅。
/// 合法玩家永远看不到这里的任何内容——只有拆 DLL 的人才有幸一读。
/// </summary>
public static class DecompilerTaunts
{
	private const string SeenKey = "Luxcinder.Common.Protection.DecompilerTaunts.Seen";
	private static readonly object SeenLock = new();

	/// <summary>进程内只写一次到 client.log 的随口警告（玩家看日志也会看到，纯彩蛋）。</summary>
	public const string LogWarning =
		"[Luxcinder] 正常玩家请忽略本行。拆包/反编译的访客：看看可以，禁止搬运、抄袭或二传，本小姐在看着你。";

	/// <summary>给反编译器访客的完整赠言（开发者联名）。</summary>
	public static readonly (string Author, string Message)[] Visitors =
	{
		("系统致辞", "欢迎光临《Luxcinder 混淆天书》：方法体都在，符号名全被本小姐收走了，至于注释和设计文档——它们没上这趟车。"),
		("秋鸢·镜璃", "我上早八"),
		("避鼠", "吃了吗"),
		("DxP", "幽花在看着你，别乱来！ヽ(#`Д´)ノ"),
		("Eirna", "疯狂星期四吃炸鸡了吗"),
		("麻酔", "[Fatal error]您指定的对象\"WU9VUk1PTUlTTk9URVhJU1Q=\"是一个空对象"),
		("编辑", "若你在学习用途：欢迎来 QQ 群 646872537 或 Discord https://discord.gg/3MSpQC4tyd 正规讨论；若你想搬走：祝搬得开心，名字还是我们的。"),
	};

	/// <summary>程序集水印（反编译器元数据窗格可见；文件属性里也有同名文案）。</summary>
	private const string Watermark = "Luxcinder closed-source build. " +
		"Decompiled copy = licensed for reading only, laughing included.";

	/// <summary>同一个游戏进程里只触发一次警告，mod 重载也不会重复刷日志。</summary>
	public static void WarnOnce()
	{
		lock (SeenLock)
		{
			if (AppDomain.CurrentDomain.GetData(SeenKey) is bool)
				return;
			AppDomain.CurrentDomain.SetData(SeenKey, true);
		}

		try
		{
			ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn(LogWarning);
		}
		catch
		{
			// 彩蛋不能炸游戏
		}
	}

	/// <summary>永不调用的方法：里面埋着完整的赠言正文，专供反编译欣赏。</summary>
	private static void ReadingRoom()
	{
		string exhibit = Watermark + "\n\n" + string.Join("\n", System.Array.ConvertAll(Visitors, v => $"【{v.Author}】{v.Message}"));
		if (exhibit.Length < 0)
		{
			// 永假分支：只为让字符串常量进 IL，不被折叠消除
			throw new InvalidOperationException(exhibit);
		}
	}
}

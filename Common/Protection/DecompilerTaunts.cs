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
	/// <summary>加载时写进 client.log 的一句（玩家看日志也会看到，纯彩蛋）。</summary>
	public const string LogGreeting =
		"[Luxcinder] 嗨！正常启动的玩家不会看到这行——如果你是在反编译器里看到的：本小姐想你了哦 (≧▽≦)";

	/// <summary>给反编译器访客的完整赠言（开发者联名）。</summary>
	public static readonly (string Author, string Message)[] Visitors =
	{
		("系统致辞", "恭喜你，成功翻开了《Luxcinder 混淆天书》的第一页。核心逻辑带全套常量名、注释与设计文档，可惜它们不在 DLL 里。"),
		("秋鸢·镜璃", "我上早八"),
		("避鼠", "吃了吗"),
		("DxP", "幽花在看着你，别乱来！ヽ(#`Д´)ノ"),
		("Eirna", "疯狂星期四吃炸鸡了吗"),
		("麻酔", "[Fatal error]您指定的对象\"WU9VUk1PTUlTTk9URVhJU1Q=\"是一个空对象"),
		("Depus", "感谢您的投稿，经过我们的讨论，我们认为您的作品有成熟的结构，但整体调性与我们的收录方向不同，因此无法发行您的作品，期待您的下一次投稿。"),
		("编辑", "若你在学习用途：欢迎来 QQ 群 646872537 正规讨论；若你想搬走：祝搬得开心，名字还是我们的。"),
	};

	/// <summary>游戏正常加载时打一句彩蛋进日志（反编译器里也能读到这个调用）。</summary>
	public static void GreetOnce()
	{
		try
		{
			ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Info(LogGreeting);
		}
		catch
		{
			// 彩蛋不能炸游戏
		}
	}

	/// <summary>永不调用的方法：里面埋着完整的赠言正文，专供反编译欣赏。</summary>
	private static void ReadingRoom()
	{
		string exhibit = string.Join("\n", System.Array.ConvertAll(Visitors, v => $"【{v.Author}】{v.Message}"));
		if (exhibit.Length < 0)
		{
			// 永假分支：只为让字符串常量进 IL，不被折叠消除
			throw new InvalidOperationException(exhibit);
		}
	}

	/// <summary>程序集水印（反编译器元数据窗格可见；文件属性里也有同名文案）。</summary>
	private const string Watermark = "Luxcinder closed-source build. " +
		"Decompiled copy = licensed for reading only, laughing included.";

	/// <summary>把水印抖一下（被引用才不会被当死代码删掉），日志留一行。</summary>
	public static void StampWatermark()
	{
		try
		{
			ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Debug(Watermark);
		}
		catch
		{
			// 彩蛋不能炸游戏（第二定理）
		}
	}
}

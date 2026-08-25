using Terraria.Localization;

namespace Luxcinder.Functions.Features.Guidance.Story;

internal static class GuideStoryDialogueCatalog
{
    private const string IntroductionRoot = "Mods.Luxcinder.Guidance.Story.Introduction";

    public static GuideStoryDialogue CreateIntroduction()
    {
        string reply = Language.GetTextValue(IntroductionRoot + ".Reply");
        return new GuideStoryDialogue(
            "guide.introduction",
            Language.GetTextValue(IntroductionRoot + ".Opening"),
            new[]
            {
                new GuideStoryOption(Language.GetTextValue(IntroductionRoot + ".OptionIdentity"), reply),
                new GuideStoryOption(Language.GetTextValue(IntroductionRoot + ".OptionInventory"), reply),
            });
    }
}

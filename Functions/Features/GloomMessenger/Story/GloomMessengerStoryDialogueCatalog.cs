using Terraria.Localization;

namespace Luxcinder.Functions.Features.GloomMessenger.Story;

internal static class GloomMessengerStoryDialogueCatalog
{
    private const string IntroductionRoot = "Mods.Luxcinder.GloomMessenger.Story.Introduction";

    public static GloomMessengerStoryDialogue CreateIntroduction()
    {
        string reply = Language.GetTextValue(IntroductionRoot + ".Reply");
        return new GloomMessengerStoryDialogue(
            "gloom_messenger.introduction",
            Language.GetTextValue(IntroductionRoot + ".Opening"),
            new[]
            {
                new GloomMessengerStoryOption(Language.GetTextValue(IntroductionRoot + ".OptionIdentity"), reply),
                new GloomMessengerStoryOption(Language.GetTextValue(IntroductionRoot + ".OptionInventory"), reply),
            });
    }
}

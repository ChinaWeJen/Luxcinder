#nullable enable

namespace Luxcinder.Functions.Features.Dialogue.UI;

public static class DialogueAssetPaths
{
    public const string Root = "Luxcinder/Assets/Textures/UI/Dialogue";

    public const string AvatarComponentsRoot = Root + "/AvatarComponents";
    public const string AvatarOuterFrameRoot = Root + "/AvatarOuterFrame";

    public const string AvatarOuterFrameComponents1 = AvatarOuterFrameRoot + "/AvatarComponents1";

    public const string DialoguePanel = Root + "/DialoguePanel";
    public const string NameFrame = Root + "/NameFrame";
    public const string NextStepHover = Root + "/NextStep_Hover";
    public const string TopicNotSelected = Root + "/TopicNotSelected";
    public const string TopicSelected = Root + "/TopicSelected";

    public const string SiayStrangerIdle = AvatarComponentsRoot + "/StrangerStateNormal";
    public const string SiayStrangerSpeaking = AvatarComponentsRoot + "/StrangerStateSpeaking";

    public const string SiayCalmIdle = AvatarComponentsRoot + "/NormalAndCalmState";
    public const string SiayCalmSpeaking = AvatarComponentsRoot + "/SpeakingMoments";

    // 女主（冉妮娅）全身立绘：单帧静态图，不是 128x128 序列帧
    public const string RaniyaFullBody = AvatarComponentsRoot + "/RaniaCharacterImage1";
}

using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public partial class Same : UdonSharpBehaviour
{
}

public partial class Same
{
    [UdonSynced] private int score;
}

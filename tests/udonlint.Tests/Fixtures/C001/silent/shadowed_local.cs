using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ShadowedLocal : UdonSharpBehaviour
{
    [UdonSynced] public int score;
    public void Interact()
    {
        var score = 0;
        score = 10;
    }
}

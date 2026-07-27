using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class ManualRequest : UdonSharpBehaviour
{
    [UdonSynced] public int score;
    public void Interact()
    {
        score = 10;
        RequestSerialization();
    }
}

using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class IncrementSparse : UdonSharpBehaviour
{
    [UdonSynced] public int score; // expect: C001 info
    public void Interact()
    {
        score++;
    }
}

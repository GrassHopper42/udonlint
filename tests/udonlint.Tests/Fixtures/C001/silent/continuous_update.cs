using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ContinuousUpdate : UdonSharpBehaviour
{
    [UdonSynced] public float position;
    public void Update() { position = transform.position.x; }
}

using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class Timer : UdonSharpBehaviour
{
    [UdonSynced] private int t;
}

public class Timer<T>
{
}

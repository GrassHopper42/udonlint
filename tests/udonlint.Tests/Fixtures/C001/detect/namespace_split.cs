using UdonSharp;
namespace A
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public partial class Same : UdonSharpBehaviour
    {
    }
}
namespace B
{
    public partial class Same : UdonSharpBehaviour
    {
        [UdonSynced] public int score; // expect: C001 warning
    }
}

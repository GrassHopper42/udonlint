using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class LocalFunctionDirective : UdonSharpBehaviour
{
    public void Trigger()
    {
        // udonlint: disable-next-line C001 -- 로컬 함수 선언은 억제 대상이 아님
        void Sync() // expect: M002 warning
        {
            RequestSerialization(); // expect: C001 error
        }
        Sync();
    }
}

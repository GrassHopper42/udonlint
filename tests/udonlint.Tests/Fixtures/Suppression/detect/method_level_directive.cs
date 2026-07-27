public class MethodLevelDirective
{
    // udonlint: disable-next-line P001 -- 메서드 선언은 억제 대상이 아님
    public void Update() // expect: M002 warning
    {
        GameObject.Find("Target"); // expect: P001 warning
    }
}

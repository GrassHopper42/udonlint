public class IfHeaderCondition
{
    public void Update()
    {
        // udonlint: disable-next-line P001 -- 조건 헤더는 커버 범위
        if (GameObject.Find("x") != null) { }
    }
}

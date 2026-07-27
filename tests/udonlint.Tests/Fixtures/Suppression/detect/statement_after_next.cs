public class StatementAfterNext
{
    public void Update()
    {
        // udonlint: disable-next-line P001 -- 바로 다음 문장만 억제됨
        GetComponent<Renderer>();
        GameObject.Find("Target"); // expect: P001 warning
    }
}

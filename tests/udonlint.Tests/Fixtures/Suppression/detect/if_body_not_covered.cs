public class IfBodyNotCovered
{
    public void Update()
    {
        // udonlint: disable-next-line P001 -- 헤더까지만 커버됨
        if (true)
        {
            GameObject.Find("x"); // expect: P001 warning
        }
    }
}

public class LabeledBlockNotSuppressed
{
    public void Update()
    {
        // udonlint: disable-next-line P001 -- 라벨 뒤 블록은 대상 불가 // expect: M002 warning
        again: { GetComponent<object>(); } // expect: P001 warning
    }
}

/// <summary>Something MinHeap can order and find again in O(1) via HeapIndex.</summary>
public interface IHeapItem<T> : System.IComparable<T>
{
    /// Position in the heap's backing list. Managed by MinHeap — do not set.
    int HeapIndex { get; set; }
}

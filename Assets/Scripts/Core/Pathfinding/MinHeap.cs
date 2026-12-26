using System.Collections.Generic;

/// <summary>
/// Binary min-heap. Each item may be in the heap at most once; to lower an
/// item's priority after inserting it, change its key and call DecreaseKey.
/// </summary>
public class MinHeap<T> where T : class, IHeapItem<T>
{
    private readonly List<T> _items = new List<T>();
    public int Count { get { return _items.Count; } }

    public void Push(T item)
    {
        item.HeapIndex = _items.Count;
        _items.Add(item);
        SiftUp(item.HeapIndex);
    }

    public T Pop()
    {
        T top = _items[0];
        int last = _items.Count - 1;
        _items[0] = _items[last];
        _items[0].HeapIndex = 0;
        _items.RemoveAt(last);
        if (_items.Count > 0) SiftDown(0);
        top.HeapIndex = -1;
        return top;
    }

    public bool Contains(T item)
    {
        int i = item.HeapIndex;
        return i >= 0 && i < _items.Count && ReferenceEquals(_items[i], item);
    }

    /// Call after lowering an item's key to move it up to its new place.
    public void DecreaseKey(T item)
    {
        if (Contains(item)) SiftUp(item.HeapIndex);
    }

    void SiftUp(int i)
    {
        while (i > 0)
        {
            int parent = (i - 1) / 2;
            if (_items[i].CompareTo(_items[parent]) >= 0) break;
            Swap(i, parent);
            i = parent;
        }
    }

    void SiftDown(int i)
    {
        while (true)
        {
            int left = 2 * i + 1, right = 2 * i + 2, smallest = i;
            if (left  < _items.Count && _items[left ].CompareTo(_items[smallest]) < 0) smallest = left;
            if (right < _items.Count && _items[right].CompareTo(_items[smallest]) < 0) smallest = right;
            if (smallest == i) break;
            Swap(i, smallest);
            i = smallest;
        }
    }

    void Swap(int a, int b)
    {
        T tmp     = _items[a];
        _items[a] = _items[b];
        _items[b] = tmp;
        _items[a].HeapIndex = a;
        _items[b].HeapIndex = b;
    }
}

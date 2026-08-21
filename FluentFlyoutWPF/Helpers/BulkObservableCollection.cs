using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace FluentFlyoutWPF.Helpers;

public class BulkObservableCollection<T> : ObservableCollection<T>
{
    private bool _isNotificationSuspended;

    #region Initialization & Batch Mutation API

    public BulkObservableCollection() : base() { }
    public BulkObservableCollection(IEnumerable<T> collection) : base(collection) { }

    public void AddRange(IEnumerable<T> collection)
    {
        if (collection == null) throw new ArgumentNullException(nameof(collection));

        _isNotificationSuspended = true;
        try
        {
            if (Items is List<T> list && collection is ICollection<T> col)
            {
                int needed = list.Count + col.Count;
                if (list.Capacity < needed)
                {
                    list.Capacity = needed;
                }
            }
            foreach (var item in collection)
            {
                Items.Add(item);
            }
        }
        finally
        {
            _isNotificationSuspended = false;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }

    public void ReplaceAll(IEnumerable<T> collection)
    {
        _isNotificationSuspended = true;
        try
        {
            Items.Clear();
            if (collection != null)
            {
                if (Items is List<T> list && collection is ICollection<T> col)
                {
                    if (list.Capacity < col.Count)
                    {
                        list.Capacity = col.Count;
                    }
                }
                foreach (var item in collection)
                {
                    Items.Add(item);
                }
            }
        }
        finally
        {
            _isNotificationSuspended = false;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }

    #endregion

    #region Suspended Notification Event Interceptor

    protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
    {
        if (!_isNotificationSuspended)
        {
            base.OnCollectionChanged(e);
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (!_isNotificationSuspended)
        {
            base.OnPropertyChanged(e);
        }
    }

    #endregion
}

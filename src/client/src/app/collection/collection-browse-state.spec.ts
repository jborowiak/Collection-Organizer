import { CollectionBrowseState, MAX_AGE_MS } from './collection-browse-state';

describe('CollectionBrowseState', () => {
  it('is reused for ten minutes after a page was loaded', () => {
    const state = new CollectionBrowseState();
    expect(state.isFresh()).toBe(false);

    state.loadedPages.set(1);
    state.loadedAt = 1_000_000;
    expect(state.isFresh(1_000_000 + MAX_AGE_MS - 1)).toBe(true);
    expect(state.isFresh(1_000_000 + MAX_AGE_MS)).toBe(false);
  });

  it('knows whether more items can be loaded', () => {
    const state = new CollectionBrowseState();
    expect(state.hasMore()).toBe(true);

    state.items.set([{ id: 'a', name: 'A', createdAt: '', photoCount: 0, thumbnailUrl: null }]);
    state.total.set(1);
    expect(state.hasMore()).toBe(false);
  });

  it('forgets the items but keeps filter and sort', () => {
    const state = new CollectionBrowseState();
    state.name.set('café');
    state.sort.set('Name');
    state.items.set([{ id: 'a', name: 'A', createdAt: '', photoCount: 0, thumbnailUrl: null }]);
    state.total.set(1);
    state.loadedPages.set(1);

    state.clear();

    expect(state.items()).toEqual([]);
    expect(state.total()).toBeNull();
    expect(state.loadedPages()).toBe(0);
    expect(state.name()).toBe('café');
    expect(state.sort()).toBe('Name');
  });
});

const FEED_INITIAL = 3;
const FEED_PREFETCH = 18;
const HISTORY_INITIAL = 3;

const state = {
  promise: null,
  data: null,
  error: null
};

const filterHidden = (items, hidden) => {
  if (!Array.isArray(items)) return [];
  if (!Array.isArray(hidden) || hidden.length === 0) return items;
  return items.filter((item) => !hidden.includes(item.id));
};

const loadFeedData = async () => {
  const token = localStorage.getItem('token');
  if (!token) {
    state.data = null;
    return null;
  }

  const headers = { 'Authorization': `Bearer ${token}` };
  const hidden = JSON.parse(localStorage.getItem('hidden_candidates') || '[]');

  try {
    const [feedResp, historyResp] = await Promise.all([
      fetch(`http://127.0.0.1:7031/api/Matching/batch?count=${FEED_INITIAL}`, { headers }),
      fetch(`http://127.0.0.1:7031/api/Matching/history?limit=${HISTORY_INITIAL}&offset=0`, { headers })
    ]);

    if (feedResp.status === 401 || historyResp.status === 401) {
      localStorage.removeItem('token');
      state.data = null;
      state.promise = null;
      return null;
    }

    if (!feedResp.ok) throw new Error('batch fetch failed');

    const feedData = await feedResp.json();
    const feedInitial = filterHidden(feedData, hidden);

    let historyItems = [];
    let historyOffset = 0;

    if (historyResp.ok) {
      const historyData = await historyResp.json();
      historyItems = Array.isArray(historyData.items) ? historyData.items : [];
      historyOffset = historyData.nextOffset ?? historyItems.length;
    }

    let feedExtra = [];
    try {
      const moreResp = await fetch(`http://127.0.0.1:7031/api/Matching/batch?count=${FEED_PREFETCH}`, { headers });
      if (moreResp.status === 401) {
        localStorage.removeItem('token');
        state.data = null;
        state.promise = null;
        return null;
      }
      if (moreResp.ok) {
        const moreData = await moreResp.json();
        feedExtra = filterHidden(moreData, hidden);
      }
    } catch (e) {
      // ignore preload errors
    }

    const data = {
      feed: feedInitial.concat(feedExtra),
      history: historyItems,
      historyOffset
    };

    state.data = data;
    return data;
  } catch (e) {
    state.error = e;
    state.data = null;
    state.promise = null;
    return null;
  }
};

export const primeFeedData = () => {
  const token = localStorage.getItem('token');
  if (!token) {
    state.data = null;
    state.error = null;
    return Promise.resolve(null);
  }

  if (state.promise) return state.promise;

  state.promise = loadFeedData();
  return state.promise;
};

export const getPrefetchedFeed = () => state.data;

export const clearFeedPrefetch = () => {
  state.promise = null;
  state.data = null;
  state.error = null;
};

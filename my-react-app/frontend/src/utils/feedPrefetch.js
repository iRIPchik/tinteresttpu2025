const API_BASE = 'http://127.0.0.1:7031';
const FEED_INITIAL = 3;
const FEED_PREFETCH = 18;
const HISTORY_INITIAL = 3;
const SESSION_KEY = 'match_session_id';

const state = {
  promise: null,
  data: null,
  error: null,
  sessionId: null
};

const getSessionId = () => state.sessionId || localStorage.getItem(SESSION_KEY);

const setSessionId = (sessionId) => {
  state.sessionId = sessionId || null;
  if (sessionId) {
    localStorage.setItem(SESSION_KEY, sessionId);
  } else {
    localStorage.removeItem(SESSION_KEY);
  }
};

const filterHidden = (items, hidden) => {
  if (!Array.isArray(items)) return [];
  if (!Array.isArray(hidden) || hidden.length === 0) return items;
  return items.filter((item) => !hidden.includes(item.id));
};

const buildBatchUrl = (count, sessionId) => {
  const params = new URLSearchParams({ count: String(count) });
  if (sessionId) params.set('sessionId', sessionId);
  return `${API_BASE}/api/Matching/batch?${params.toString()}`;
};

const loadFeedData = async () => {
  const token = localStorage.getItem('token');
  if (!token) {
    state.data = null;
    setSessionId(null);
    return null;
  }

  const headers = { 'Authorization': `Bearer ${token}` };
  const hidden = JSON.parse(localStorage.getItem('hidden_candidates') || '[]');
  const sessionId = getSessionId();

  try {
    const [feedResp, historyResp] = await Promise.all([
      fetch(buildBatchUrl(FEED_INITIAL, sessionId), { headers }),
      fetch(`${API_BASE}/api/Matching/history?limit=${HISTORY_INITIAL}&offset=0`, { headers })
    ]);

    if (feedResp.status === 401 || historyResp.status === 401) {
      localStorage.removeItem('token');
      setSessionId(null);
      state.data = null;
      state.promise = null;
      return null;
    }

    const responseSessionId = feedResp.headers.get('X-Match-Session');
    const activeSessionId = responseSessionId || sessionId;
    if (responseSessionId) setSessionId(responseSessionId);

    if (!feedResp.ok) throw new Error('batch fetch failed');

    const feedData = await feedResp.json();
    const feedInitial = filterHidden(feedData, hidden);

    let historyItems = [];
    let historyOffset = 0;

    if (historyResp.ok) {
      const historyData = await historyResp.json();
      historyItems = Array.isArray(historyData.items) ? historyData.items.slice().reverse() : [];
      historyOffset = historyData.nextOffset ?? historyItems.length;
    }

    let feedExtra = [];
    try {
      const moreResp = await fetch(buildBatchUrl(FEED_PREFETCH, activeSessionId), { headers });
      const moreSessionId = moreResp.headers.get('X-Match-Session');
      if (moreSessionId) setSessionId(moreSessionId);
      if (moreResp.status === 401) {
        localStorage.removeItem('token');
        setSessionId(null);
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
    setSessionId(null);
    return Promise.resolve(null);
  }

  if (state.promise) return state.promise;

  state.promise = loadFeedData();
  return state.promise;
};

export const getPrefetchedFeed = () => state.data;

export const getMatchSessionId = () => getSessionId();

export const setMatchSessionId = (sessionId) => setSessionId(sessionId);

export const clearFeedPrefetch = () => {
  state.promise = null;
  state.data = null;
  state.error = null;
};

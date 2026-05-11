import { API_BASE } from '../config';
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

const uniqueById = (items) => {
  if (!Array.isArray(items) || items.length === 0) return [];
  const seen = new Set();
  const out = [];
  for (const item of items) {
    const normalized = normalizeCandidate(item);
    const id = normalized?.id;
    if (!id || seen.has(id)) continue;
    seen.add(id);
    out.push(normalized);
  }
  return out;
};

const normalizeCandidate = (item) => {
  if (!item) return item;
  return {
    ...item,
    id: item.id ?? item.Id,
    firstName: item.firstName ?? item.FirstName ?? '',
    lastName: item.lastName ?? item.LastName ?? '',
    nickname: item.nickname ?? item.Nickname ?? '',
    bio: item.bio ?? item.Bio,
    city: item.city ?? item.City,
    jobTitle: item.jobTitle ?? item.JobTitle,
    avatarUrl: item.avatarUrl ?? item.AvatarUrl,
    answers: item.answers ?? item.Answers ?? [],
    matchPercentage: item.matchPercentage ?? item.MatchPercentage,
    isLikedByMe: item.isLikedByMe ?? item.IsLikedByMe ?? false,
    isMutual: item.isMutual ?? item.IsMutual ?? false
  };
};

const buildBatchUrl = (count, sessionId) => {
  const params = new URLSearchParams({ count: String(count) });
  if (sessionId) params.set('sessionId', sessionId);
  return `${API_BASE}/api/Matching/batch?${params.toString()}`;
};

const fetchBatchWithSessionFallback = async ({ count, sessionId, headers }) => {
  const firstResp = await fetch(buildBatchUrl(count, sessionId), { headers });
  const firstSessionId = firstResp.headers.get('X-Match-Session');
  if (firstSessionId) setSessionId(firstSessionId);

  if (!firstResp.ok) {
    return { response: firstResp, items: null };
  }

  const firstData = await firstResp.json();
  const firstItems = Array.isArray(firstData) ? firstData : [];

  // Session can be exhausted (all ids already in seen list). Retry once with a fresh session.
  if (firstItems.length === 0 && sessionId) {
    setSessionId(null);
    const retryResp = await fetch(buildBatchUrl(count, null), { headers });
    const retrySessionId = retryResp.headers.get('X-Match-Session');
    if (retrySessionId) setSessionId(retrySessionId);

    if (!retryResp.ok) {
      return { response: retryResp, items: null };
    }

    const retryData = await retryResp.json();
    return { response: retryResp, items: Array.isArray(retryData) ? retryData : [] };
  }

  return { response: firstResp, items: firstItems };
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
    const [feedResult, historyResp] = await Promise.all([
      fetchBatchWithSessionFallback({ count: FEED_INITIAL, sessionId, headers }),
      fetch(`${API_BASE}/api/Matching/history?limit=${HISTORY_INITIAL}&offset=0`, { headers })
    ]);
    const feedResp = feedResult.response;

    if (feedResp.status === 401 || historyResp.status === 401) {
      localStorage.removeItem('token');
      setSessionId(null);
      state.data = null;
      state.promise = null;
      return null;
    }

    const activeSessionId = getSessionId();

    if (!feedResp.ok) throw new Error('batch fetch failed');

    const feedInitial = uniqueById(filterHidden(feedResult.items, hidden));

    let historyItems = [];
    let historyOffset = 0;

    if (historyResp.ok) {
      const historyData = await historyResp.json();
      historyItems = Array.isArray(historyData.items) ? uniqueById(historyData.items.slice().reverse()) : [];
      historyOffset = historyData.nextOffset ?? historyItems.length;
    }

    let feedExtra = [];
    try {
      const moreResult = await fetchBatchWithSessionFallback({
        count: FEED_PREFETCH,
        sessionId: activeSessionId,
        headers
      });
      const moreResp = moreResult.response;
      if (moreResp.status === 401) {
        localStorage.removeItem('token');
        setSessionId(null);
        state.data = null;
        state.promise = null;
        return null;
      }
      if (moreResp.ok) {
        feedExtra = uniqueById(filterHidden(moreResult.items, hidden));
      }
    } catch (e) {
      // ignore preload errors
    }

    const historyIdSet = new Set(historyItems.map((x) => x.id));
    const mergedFeed = uniqueById(feedInitial.concat(feedExtra))
      .filter((item) => !historyIdSet.has(item.id));

    const data = {
      feed: mergedFeed,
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

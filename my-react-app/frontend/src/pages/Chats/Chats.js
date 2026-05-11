import React, { useEffect, useMemo, useRef, useState, useLayoutEffect } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { FRONT_DEFAULT_AVATAR, resolveAvatarUrl } from '../../utils/avatar';
import Вова from './Вова.jpg'
import Котеры from './Котеры.jpg'
import Оля from './Оля.jpg'
import Машуля from './Машуля.jpg'
import Союз_кистей_и_мысли from './Союз_кистей_и_мысли.jpg'
import Книги_это_любовь from './Книги_это_любовь.jpg'
import Настя from './Настя.jpg'
import фото from './фото.jpg'
import { API_BASE, MESSENGER_API_BASE, NOTIFICATION_API_BASE } from '../../config';

const demoChats = [
  { id: 1, name: 'Клуб анонимных игроманов', message: 'Никита: Я сегодня занят', time: '19:48', unread: 1, avatar: 'https://placehold.co/50x50/8BABD8/white?text=K', type: 'group' },
  { id: 2, name: 'Котеры', message: 'Аня: У меня есть печеньки :D', time: '18:30', unread: 2, avatar: Котеры, type: 'group' },
  { id: 3, name: 'Владимир', message: 'Я с радостью. Сегодня в 18:00 😊', time: '18:16', active: true, avatar: Вова },
  { id: 4, name: 'Настя', message: 'Я уехала жить в Лондон 🎉🚀', time: '18:02', avatar: Настя },
  { id: 5, name: 'Машуля', message: 'Зацени мем))', time: '17:42', avatar: Машуля },
  { id: 6, name: 'Книги — это любовь', message: 'Илья: Всем советую почитать Мастер и Маргарита 😌', time: '17:08', avatar: Книги_это_любовь, type: 'group' },
  { id: 7, name: 'Артемий', message: 'Наши выиграли со счётом 4:2', time: '16:15', avatar: 'https://placehold.co/50x50/90EE90/white?text=A' },
  { id: 8, name: 'Оля', message: 'Я на месте 💜', time: 'Ср', avatar: Оля },
  { id: 9, name: 'Союз кистей и мысли', message: <span>Эмили: <img src={фото} alt="фото" className="w-4 h-4 inline-block object-cover rounded-sm mx-1"/> Афигенно</span>, time: 'Чт', avatar: Союз_кистей_и_мысли, type: 'group' },
];

const demoMessages = [
  { id: 'demo-1', direction: 'in', text: 'Привет! Давай сходим сегодня в кино?', time: '18:12', createdAt: '2025-12-01T18:12:00' },
  { id: 'demo-2', direction: 'out', text: 'Привет', time: '18:15', createdAt: '2025-12-01T18:15:00' },
  { id: 'demo-3', direction: 'out', text: 'Я с радостью. Сегодня в 18:00? 😊', time: '18:16', createdAt: '2025-12-01T18:16:00' }
];

const safeParseJson = (value) => {
  if (!value) return null;
  if (typeof value === 'object') return value;
  try {
    return JSON.parse(value);
  } catch {
    return null;
  }
};

const normalizeNotification = (raw) => ({
  id: raw?.id || raw?.Id,
  type: (raw?.type || raw?.Type || '').trim(),
  payloadJson: raw?.payloadJson ?? raw?.PayloadJson
});

const mapMessageNotifications = (rawList) => {
  if (!Array.isArray(rawList)) return [];
  return rawList
    .map(normalizeNotification)
    .filter((item) => item.type === 'message_received')
    .map((item) => {
      const payload = safeParseJson(item.payloadJson);
      const conversationId = payload?.conversationId;
      if (!item.id || !conversationId) return null;
      return { id: item.id, conversationId };
    })
    .filter(Boolean);
};

const buildUnreadByConversation = (notifications) => {
  const map = {};
  notifications.forEach((item) => {
    map[item.conversationId] = (map[item.conversationId] || 0) + 1;
  });
  return map;
};

const getStoredUserId = () => {
  try {
    const raw = localStorage.getItem('user');
    if (!raw) return null;
    const parsed = JSON.parse(raw);
    return parsed?.userId || parsed?.UserId || null;
  } catch {
    return null;
  }
};

const formatChatTime = (value) => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
};

const formatMessageTime = (value) => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
};

const buildDisplayName = (profile) => {
  const fullName = [profile?.firstName, profile?.lastName].filter(Boolean).join(' ').trim();
  return fullName || profile?.nickname || 'Без имени';
};

const buildMessagePreview = (text, senderId, currentUserId, chatName) => {
  const trimmed = (text || '').trim();
  if (!trimmed) return '';
  if (senderId && currentUserId && senderId === currentUserId) return `\u0412\u044b: ${trimmed}`;
  if (senderId) return `${chatName}: ${trimmed}`;
  return trimmed;
};

const buildChatItem = ({ profile, otherUserId, conversationId, createdAt, lastMessage, currentUserId, isBackend }) => {
  const name = buildDisplayName(profile);
  const message = lastMessage
    ? buildMessagePreview(lastMessage.text, lastMessage.senderId, currentUserId, name)
    : (isBackend ? '...' : '');
  const timeSource = lastMessage?.createdAt || createdAt;

  return {
    id: conversationId,
    name,
    message,
    time: timeSource ? formatChatTime(timeSource) : '',
    activityAt: timeSource || null,
    unread: 0,
    avatar: profile?.avatarUrl ? resolveAvatarUrl(profile.avatarUrl) : FRONT_DEFAULT_AVATAR,
    type: 'direct',
    otherUserId,
    isBackend,
    isPending: !isBackend
  };
};

const fetchProfileById = async (userId, token) => {
  if (!userId || !token) return null;

  try {
    const profileResponse = await fetch(`${API_BASE}/api/Profile/by-id/${userId}`, {
      headers: {
        'Authorization': `Bearer ${token}`
      }
    });

    if (!profileResponse.ok) return null;
    return await profileResponse.json();
  } catch {
    return null;
  }
};

const formatDateLabel = (value) => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  const dayMonth = date.toLocaleDateString('ru-RU', { day: 'numeric', month: 'long' });
  return `${dayMonth} ${date.getFullYear()} год`;
};

const isOutgoingMessage = (message, currentUserId) => {
  if (message?.senderId && currentUserId) {
    return message.senderId === currentUserId;
  }
  return message?.direction === 'out';
};

const normalizeQuery = (value) => value.trim().toLowerCase();

const toActivityEpoch = (value) => {
  if (!value) return 0;
  const date = new Date(value);
  const epoch = date.getTime();
  return Number.isNaN(epoch) ? 0 : epoch;
};

const sortChatsByActivity = (items) => (
  [...items].sort((a, b) => {
    const diff = toActivityEpoch(b.activityAt) - toActivityEpoch(a.activityAt);
    if (diff !== 0) return diff;
    return String(a.id).localeCompare(String(b.id));
  })
);

const buildMessageRows = (messages) => {
  const rows = [];
  let lastDateKey = null;

  messages.forEach((message) => {
    const createdAt = message?.createdAt;
    const date = createdAt ? new Date(createdAt) : null;
    const dateKey = date && !Number.isNaN(date.getTime()) ? date.toDateString() : null;

    if (dateKey && dateKey !== lastDateKey) {
      rows.push({ type: 'date', id: `date-${dateKey}`, label: formatDateLabel(createdAt) });
      lastDateKey = dateKey;
    }

    rows.push({ type: 'message', id: message.id, message });
  });

  return rows;
};

function Chats() {
  const navigate = useNavigate();
  const location = useLocation();
  useEffect(() => {
    const token = localStorage.getItem('token');
    if (!token) {
      navigate('/log_in');
    }
  }, [navigate]);
  const chatContainerRef = useRef(null);
  const prevScrollHeightRef = useRef(null);
  const [isLoadingHistory, setIsLoadingHistory] = useState(false);
  const [isLiked, setIsLiked] = useState(true);
  const [showBlockModal, setShowBlockModal] = useState(false);
  const [chatItems, setChatItems] = useState([]);
  const [selectedChat, setSelectedChat] = useState(null);
  const [showChatPanel, setShowChatPanel] = useState(window.innerWidth >= 768);

  useEffect(() => {
    // when a chat is selected, ensure panel is visible (desktop and mobile behavior)
    if (selectedChat) {
      setShowChatPanel(true);
    } else if (window.innerWidth < 768) {
      setShowChatPanel(false);
    }
  }, [selectedChat]);
  const [messagesByChatId, setMessagesByChatId] = useState({});
  const [searchResultsByChatId, setSearchResultsByChatId] = useState({});
  const [blockedByChatId, setBlockedByChatId] = useState({});
  const [messageText, setMessageText] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [showSearchModal, setShowSearchModal] = useState(false);
  const [messageNotifications, setMessageNotifications] = useState([]);
  const notificationsPolling = useRef(null);
  const currentUserId = getStoredUserId();
  const unreadByConversation = useMemo(
    () => buildUnreadByConversation(messageNotifications),
    [messageNotifications]
  );
  const isPendingChat = Boolean(selectedChat?.isPending);
  const isDemoChat = Boolean(selectedChat && !selectedChat.isBackend && !selectedChat.isPending);
  const activeMessages = selectedChat?.isBackend
    ? (messagesByChatId[selectedChat.id] || [])
    : (isDemoChat ? demoMessages : []);
  const normalizedQuery = normalizeQuery(searchQuery);
  const demoSearchMessages = normalizedQuery
    ? demoMessages.filter((message) => (message.text || '').toLowerCase().includes(normalizedQuery))
    : demoMessages;
  const searchResults = selectedChat?.isBackend
    ? (searchResultsByChatId[selectedChat.id] || [])
    : [];
  const displayMessages = normalizedQuery
    ? (selectedChat?.isBackend ? searchResults : (isDemoChat ? demoSearchMessages : []))
    : activeMessages;
  const messageRows = buildMessageRows(displayMessages);
  const firstIncomingId = displayMessages.find((message) => !isOutgoingMessage(message, currentUserId))?.id;
  const isBlocked = selectedChat ? Boolean(blockedByChatId[selectedChat.id]) : false;

   // NEW: Auto-sync conversations for any existing mutual likes
   useEffect(() => {
     const runSync = async () => {
       const token = localStorage.getItem('token');
       if (!token) return;
       try {
         // This endpoint ensures conversations exist for all mutual likes
         await fetch(`${API_BASE}/api/Likes/sync-conversations`, {
           method: 'POST',
           headers: { 'Authorization': `Bearer ${token}` }
         });
       } catch (error) {
         console.warn("Failed to sync conversations", error);
       }
     };
     runSync();
   }, []);

  useEffect(() => {
    let isActive = true;
    const requestedUserId = new URLSearchParams(location.search).get('userId')?.trim();

    const loadConversations = async () => {
      const token = localStorage.getItem('token');
      if (!token) return;

      try {
        const response = await fetch(`${MESSENGER_API_BASE}/api/conversations`, {
          headers: {
            'Authorization': `Bearer ${token}`
          }
        });

        if (!response.ok) return;

        const data = await response.json();
        const conversations = Array.isArray(data) ? data : [];

        const userId = getStoredUserId();
        const chatsFromApi = await Promise.all(conversations.map(async (conversation) => {
          const participants = Array.isArray(conversation.participantIds)
            ? conversation.participantIds
            : [];
          const otherUserId = participants.find((id) => id !== userId) || participants[0] || '';

          const profile = await fetchProfileById(otherUserId, token);

          return buildChatItem({
            profile,
            otherUserId,
            conversationId: conversation.id,
            createdAt: conversation.createdAt,
            lastMessage: conversation.lastMessage,
            currentUserId: userId,
            isBackend: true
          });
        }));

        let pendingChat = null;

        if (requestedUserId) {
          pendingChat = chatsFromApi.find((chat) => chat.otherUserId === requestedUserId) || null;

          if (!pendingChat) {
            const profile = await fetchProfileById(requestedUserId, token);
            pendingChat = buildChatItem({
              profile,
              otherUserId: requestedUserId,
              conversationId: `pending-${requestedUserId}`,
              createdAt: null,
              lastMessage: null,
              currentUserId: userId,
              isBackend: false
            });
          }
        }

        const sortedChats = sortChatsByActivity(chatsFromApi);

        if (!isActive) return;
        setChatItems(sortedChats);
        
        if (pendingChat) {
          setSelectedChat(pendingChat);
        } else {
          setSelectedChat(sortedChats[0] || null);
        }
      } catch (error) {
        console.error('Messenger load error:', error);
      }
    };

    loadConversations();

    return () => {
      isActive = false;
    };
  }, [location.search]);

  useEffect(() => {
    let isActive = true;

    const loadNotifications = async () => {
      const token = localStorage.getItem('token');
      if (!token) {
        if (isActive) setMessageNotifications([]);
        return;
      }

      try {
        const response = await fetch(`${NOTIFICATION_API_BASE}/api/notifications`, {
          headers: {
            'Authorization': `Bearer ${token}`
          }
        });

        if (!response.ok) {
          if (response.status === 401 && isActive) setMessageNotifications([]);
          return;
        }

        const data = await response.json();
        if (!isActive) return;

        const mapped = mapMessageNotifications(data);
        setMessageNotifications(mapped);
      } catch (error) {
        console.error('Notifications load error:', error);
      }
    };

    loadNotifications();
    notificationsPolling.current = window.setInterval(loadNotifications, 8000);

    return () => {
      isActive = false;
      if (notificationsPolling.current) window.clearInterval(notificationsPolling.current);
    };
  }, []);

  useEffect(() => {
    let isActive = true;
    const conversationId = selectedChat?.id;
    if (!selectedChat?.isBackend || !conversationId) return undefined;

    const loadMessages = async () => {
      const token = localStorage.getItem('token');
      if (!token) return;

      try {
        fetch(`${MESSENGER_API_BASE}/api/conversations/${conversationId}/messages/read`, {
            method: 'PUT',
            headers: { 'Authorization': `Bearer ${token}` }
        }).catch(() => {});

        const response = await fetch(`${MESSENGER_API_BASE}/api/conversations/${conversationId}/messages?limit=50`, {
          headers: {
            'Authorization': `Bearer ${token}`
          }
        });

        if (!response.ok) return;

        const data = await response.json();
        const mapped = Array.isArray(data)
          ? data.map((message) => ({
              id: message.id,
              senderId: message.senderId,
              text: message.text,
              isRead: message.isRead,
              createdAt: message.createdAt,
              attachments: message.attachments || []
            }))
          : [];

        if (!isActive) return;

        setMessagesByChatId((prev) => ({
          ...prev,
          [conversationId]: mapped
        }));

        if (mapped.length > 0) {
          const lastMessage = mapped[mapped.length - 1];
          setChatItems((prev) => sortChatsByActivity(prev.map((chat) => (
            chat.id === conversationId
              ? {
                  ...chat,
                  message: buildMessagePreview(lastMessage.text, lastMessage.senderId, currentUserId, chat.name),
                  time: formatChatTime(lastMessage.createdAt),
                  activityAt: lastMessage.createdAt
                }
              : chat
          ))));
        }
      } catch (error) {
        console.error('Messages load error:', error);
      }
    };

    loadMessages();
    const intervalId = setInterval(loadMessages, 5000);

    return () => {
      isActive = false;
      clearInterval(intervalId);
    };
  }, [selectedChat?.id, selectedChat?.isBackend]);

  useEffect(() => {
    if (!selectedChat?.isBackend || !selectedChat?.id) return;
    const idsToRead = messageNotifications
      .filter((item) => item.conversationId === selectedChat.id)
      .map((item) => item.id);
    if (idsToRead.length === 0) return;

    const token = localStorage.getItem('token');
    if (!token) return;

    const markRead = async () => {
      try {
        await Promise.all(idsToRead.map((id) => (
          fetch(`${NOTIFICATION_API_BASE}/api/notifications/${id}/read`, {
            method: 'POST',
            headers: {
              'Authorization': `Bearer ${token}`
            }
          }).catch(() => null)
        )));
      } catch (error) {
        console.error('Notification read error:', error);
      }

      setMessageNotifications((prev) => prev.filter((item) => !idsToRead.includes(item.id)));
    };

    markRead();
  }, [selectedChat?.id, selectedChat?.isBackend, messageNotifications]);

  useEffect(() => {
    if (isBlocked) {
      setMessageText('');
    }
  }, [isBlocked]);

  useEffect(() => {
    setSearchQuery('');
  }, [selectedChat?.id]);

  useEffect(() => {
    let isActive = true;

    const loadBlockStatus = async () => {
      if (!selectedChat?.isBackend || !selectedChat.otherUserId) return;

      const token = localStorage.getItem('token');
      if (!token) return;

      try {
        let cursor = null;
        let blocked = false;

        do {
          const params = new URLSearchParams({ count: '100' });
          if (cursor) {
            params.set('cursor', cursor);
          }

          const response = await fetch(`${API_BASE}/api/Likes/blacklist?${params.toString()}`, {
            headers: {
              'Authorization': `Bearer ${token}`
            }
          });

          if (!response.ok) return;

          const data = await response.json();
          const items = Array.isArray(data?.items) ? data.items : [];
          blocked = items.some((item) => item?.id === selectedChat.otherUserId || item?.Id === selectedChat.otherUserId);
          cursor = data?.nextCursor;
        } while (!blocked && cursor);

        if (!isActive) return;
        setBlockedByChatId((prev) => ({ ...prev, [selectedChat.id]: blocked }));
      } catch (error) {
        console.error('Block status error:', error);
      }
    };

    loadBlockStatus();

    return () => {
      isActive = false;
    };
  }, [selectedChat?.id, selectedChat?.otherUserId, selectedChat?.isBackend]);

  useEffect(() => {
    let isActive = true;

    if (!selectedChat?.isBackend) {
      return () => {
        isActive = false;
      };
    }

    if (!normalizedQuery) {
      setSearchResultsByChatId((prev) => {
        if (!prev[selectedChat?.id]) return prev;
        const next = { ...prev };
        delete next[selectedChat.id];
        return next;
      });
      return () => {
        isActive = false;
      };
    }

    const token = localStorage.getItem('token');
    if (!token) {
      return () => {
        isActive = false;
      };
    }

    const timeoutId = setTimeout(async () => {
      try {
        const params = new URLSearchParams({
          query: normalizedQuery,
          conversationId: selectedChat.id
        });

        const response = await fetch(`${MESSENGER_API_BASE}/api/messages/search?${params.toString()}`, {
          headers: {
            'Authorization': `Bearer ${token}`
          }
        });

        if (!response.ok) return;

        const data = await response.json();
        const mapped = Array.isArray(data)
          ? data.map((message) => ({
              id: message.id,
              senderId: message.senderId,
              text: message.text,
              isRead: message.isRead,
              createdAt: message.createdAt,
              attachments: message.attachments || []
            }))
          : [];

        if (!isActive) return;
        setSearchResultsByChatId((prev) => ({ ...prev, [selectedChat.id]: mapped }));
      } catch (error) {
        console.error('Search messages error:', error);
      }
    }, 300);

    return () => {
      isActive = false;
      clearTimeout(timeoutId);
    };
  }, [normalizedQuery, selectedChat?.id, selectedChat?.isBackend]);

  useLayoutEffect(() => {
    if (chatContainerRef.current) {
        if (prevScrollHeightRef.current !== null) {
            const newHeight = chatContainerRef.current.scrollHeight;
            const diff = newHeight - prevScrollHeightRef.current;
            if (diff > 0) {
                chatContainerRef.current.scrollTop = diff;
            }
            prevScrollHeightRef.current = null;
        } else {
            // Auto-scroll to bottom on initial load or new message
            chatContainerRef.current.scrollTop = chatContainerRef.current.scrollHeight;
        }
    }
  }, [messagesByChatId, selectedChat?.id]);

  const loadOlderMessages = async () => {
    if (isLoadingHistory || !selectedChat?.isBackend || !selectedChat.id) return;
    
    const currentMessages = messagesByChatId[selectedChat.id] || [];
    if (currentMessages.length === 0) return;
    const oldestMessage = currentMessages[0]; // Assuming sorted [oldest, ..., newest] in array
    
    // Note: ensure oldestMessage.createdAt is valid
    if (!oldestMessage.createdAt) return;

    setIsLoadingHistory(true);
    const token = localStorage.getItem('token');
    
    try {
        // Save scroll height to restore position after prepend
        if (chatContainerRef.current) {
            prevScrollHeightRef.current = chatContainerRef.current.scrollHeight;
        }

        const params = new URLSearchParams({
            limit: '50',
            before: oldestMessage.createdAt
        });

        const response = await fetch(`${MESSENGER_API_BASE}/api/conversations/${selectedChat.id}/messages?${params.toString()}`, {
            headers: { 'Authorization': `Bearer ${token}` }
        });

        if (response.ok) {
            const data = await response.json();
            if (Array.isArray(data) && data.length > 0) {
                const mapped = data.map((message) => ({
                    id: message.id,
                    senderId: message.senderId,
                    text: message.text,
                    isRead: message.isRead,
                    createdAt: message.createdAt,
                    attachments: message.attachments || []
                }));

                setMessagesByChatId((prev) => ({
                    ...prev,
                    [selectedChat.id]: [...mapped, ...(prev[selectedChat.id] || [])]
                }));
            } else {
                 prevScrollHeightRef.current = null;
            }
        }
    } catch (e) {
        console.error('Load history error', e);
        prevScrollHeightRef.current = null;
    } finally {
        setIsLoadingHistory(false);
    }
  };

  const handleScroll = (e) => {
    // If scrolled to top (with small threshold)
    if (e.target.scrollTop < 10 && !isLoadingHistory) {
        loadOlderMessages();
    }
  };

  const handleSendMessage = async () => {
    const text = messageText.trim();
    if (!text || !selectedChat || isBlocked) return;

    const token = localStorage.getItem('token');
    if (!token) return;

    try {
      if (!selectedChat.isBackend) {
        if (!selectedChat.otherUserId) return;

        const response = await fetch(`${MESSENGER_API_BASE}/api/conversations/direct/${selectedChat.otherUserId}/messages`, {
          method: 'POST',
          headers: {
            'Authorization': `Bearer ${token}`,
            'Content-Type': 'application/json'
          },
          body: JSON.stringify({ text })
        });

        if (!response.ok) {
          if (response.status === 403) {
            setBlockedByChatId((prev) => ({ ...prev, [selectedChat.id]: true }));
          }
          return;
        }

        const message = await response.json();
        const conversationId = message.conversationId || message.conversationID || message.ConversationId;
        if (!conversationId) return;

        const mappedMessage = {
          id: message.id,
          senderId: message.senderId,
          text: message.text,
          isRead: message.isRead,
          createdAt: message.createdAt,
          attachments: message.attachments || []
        };

        const newChat = {
          ...selectedChat,
          id: conversationId,
          isBackend: true,
          isPending: false,
          message: buildMessagePreview(mappedMessage.text, mappedMessage.senderId, currentUserId, selectedChat.name),
          activityAt: mappedMessage.createdAt,
          time: formatChatTime(mappedMessage.createdAt),
          unread: 0
        };

        setMessagesByChatId((prev) => ({
          ...prev,
          [conversationId]: [mappedMessage]
        }));

        setChatItems((prev) => {
          const next = prev.filter((chat) => (
            chat.id !== selectedChat.id && chat.otherUserId !== selectedChat.otherUserId
          ));
          return sortChatsByActivity([newChat, ...next]);
        });

        setSelectedChat(newChat);
        setMessageText('');
        return;
      }

      const response = await fetch(`${MESSENGER_API_BASE}/api/conversations/${selectedChat.id}/messages`, {
        method: 'POST',
        headers: {
          'Authorization': `Bearer ${token}`,
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({ text })
      });

      if (!response.ok) {
        if (response.status === 403) {
          setBlockedByChatId((prev) => ({ ...prev, [selectedChat.id]: true }));
        }
        return;
      }

      const message = await response.json();
      const mappedMessage = {
        id: message.id,
        senderId: message.senderId,
        text: message.text,
        isRead: message.isRead,
        createdAt: message.createdAt
      };

      setMessagesByChatId((prev) => {
        const current = prev[selectedChat.id] || [];
        return {
          ...prev,
          [selectedChat.id]: [...current, mappedMessage]
        };
      });

      setChatItems((prev) => sortChatsByActivity(prev.map((chat) => (
        chat.id === selectedChat.id
          ? {
              ...chat,
              message: buildMessagePreview(mappedMessage.text, mappedMessage.senderId, currentUserId, selectedChat.name),
              time: formatChatTime(mappedMessage.createdAt),
              activityAt: mappedMessage.createdAt
            }
          : chat
      ))));

      setMessageText('');
    } catch (error) {
      console.error('Send message error:', error);
    }
  };

  const handleBlockUser = async () => {
    try {
        const token = localStorage.getItem('token');
        // В реальном приложении здесь должен быть ID пользователя, с которым открыт чат.
        // Для демонстрации используем заглушку или ID "Владимира" если бы он был известен.
        const userIdToBlock = selectedChat?.otherUserId || (selectedChat?.id === 3 ? "00000000-0000-0000-0000-000000000000" : "dummy-id"); 

        if (!token || !userIdToBlock) return;

        const response = await fetch(`${API_BASE}/api/Likes/blacklist/${userIdToBlock}`, {
            method: 'POST',
            headers: {
                'Authorization': `Bearer ${token}`
            }
        });

        if (!response.ok) return;

        const data = await response.json();
        const blocked = Boolean(data?.blocked);
        if (selectedChat?.id) {
          setBlockedByChatId((prev) => ({ ...prev, [selectedChat.id]: blocked }));
        }

        setShowBlockModal(false);
        // Здесь можно добавить логику удаления чата из списка или перенаправления
        console.log(blocked ? "Пользователь заблокирован" : "Пользователь разблокирован");
    } catch (error) {
        console.error("Ошибка блокировки:", error);
    }
  };

  const selectedAvatar = selectedChat?.avatar || FRONT_DEFAULT_AVATAR;
  const selectedName = selectedChat?.name || '';
  const hasUnreadMessages = messageNotifications.length > 0;

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header activeHref="/chats" authenticated hasUnreadMessages={hasUnreadMessages} />
      <main className="flex-grow w-full px-4 md:px-0 md:max-w-[82%] mx-auto pb-4 md:pb-0">
        <div className="md:max-w-[1100px] w-full relative min-h-[90vh] md:min-h-0 md:h-auto flex flex-col pt-4 md:pt-0">
            <div className="mb-3 flex-shrink-0">
                <button onClick={() => navigate(-1)} className={`text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0 ${selectedChat && window.innerWidth < 768 ? 'hidden' : ''}`}>
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                  </svg>
                  Назад
            </button>
            </div>

            <div className={`flex flex-col md:flex-row md:h-[540px] gap-5 overflow-hidden md:overflow-visible ${selectedChat ? 'h-full' : 'h-[88vh]'}`}>
                {/* Sidebar */}
                <div className={`w-full md:w-[320px] flex flex-col bg-white rounded-2xl overflow-hidden shadow-sm border-2 border-[#D1D1D1] ${selectedChat ? 'hidden md:flex' : 'flex'}`}>
                    <div className="p-3 flex items-center gap-2 border-mb border-[#E0E0E0]">
                        <button className="text-[#999] text-xl bg-transparent border-none cursor-pointer">
                            
                        </button>
                        <div className="flex-1 relative">
                            <i className="bi bi-search absolute left-3 top-1/2 -translate-y-1/2 text-[#999]"></i>
                            <input 
                                type="text" 
                                placeholder="Поиск" 
                                className="w-full pl-10 pr-4 py-2 rounded-full bg-[#F1ECE8] border-none text-sm outline-none"
                            />
                        </div>
                    </div>

                    <div className="flex-1 overflow-y-auto min-h-[600px] md:min-h-0">
                      {chatItems.map(chat => {
                            const unreadCount = chat.isBackend
                              ? (unreadByConversation[chat.id] || 0)
                              : (chat.unread || 0);
                        return (
                        <div 
                          key={chat.id} 
                          onClick={() => { setSelectedChat(chat); setShowChatPanel(true); }}
                          className={`flex items-center gap-3 p-3 cursor-pointer transition-colors ${selectedChat?.id === chat.id ? 'bg-[#F1ECE8]': 'hover:bg-[#EFEFEF]'}`}
                        >
                                <img src={chat.avatar} alt={chat.name} className="w-10 h-10 rounded-full object-cover" />
                                <div className="flex-1 min-w-0">
                                    <div className="flex justify-between items-baseline mb-1">
                                        <h3 className="text-sm font-bold text-[#2C2C2C] truncate">{chat.name}</h3>
                                        <span className="text-xs text-[#999]">{chat.time}</span>
                                    </div>
                                    <div className="flex justify-between items-center">
                                        <p className="text-xs text-[#666] truncate pr-2">{chat.message}</p>
                                        {unreadCount > 0 && (
                                            <span className="bg-[#4CD964] text-white text-[10px] font-bold px-1.5 py-0.5 rounded-full min-w-[18px] text-center">
                                                {unreadCount}
                                            </span>
                                        )}
                                    </div>
                                </div>
                            </div>
                            );
                        })}
                    </div>
                </div>

                {/* Chat Area */}
                <div className={`flex-1 flex flex-col bg-white rounded-2xl overflow-hidden shadow-sm border-2 border-[#D1D1D1] ${!showChatPanel ? 'hidden md:flex' : 'flex'}`}>
                    {/* Chat Header */}
                    <div className="h-[60px] border-mb border-[#E0E0E0] flex items-center justify-between px-3 md:px-5 bg-white">
                        <div className="flex items-center gap-3">
                            <button 
                                onClick={() => setSelectedChat(null)} 
                                className="md:hidden text-[#645D59] hover:text-[#FF6B35] bg-transparent border-none p-1 -ml-2"
                            >
                                <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                                    <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                                </svg>
                            </button>
                            <img src={selectedAvatar} alt={selectedName} className="w-10 h-10 rounded-full object-cover" />
                            <div>
                                <h3 className="text-sm font-bold text-[#2C2C2C]">{selectedName}</h3>
                                {/* <p className="text-xs text-[#999]">был в сети 5 минут назад</p> */}
                            </div>
                        </div>
                        <div className="flex gap-4 text-[#999] text-lg">
                            <button
                                onClick={() => setShowSearchModal(true)}
                                className="bg-transparent border-none cursor-pointer hover:text-[#333]"
                                title="Поиск по сообщениям"
                            >
                                <i className="bi bi-search"></i>
                            </button>
                            <button 
                                onClick={() => setShowBlockModal(true)}
                                className={`bg-transparent border-none cursor-pointer hover:text-[#FF6B35] ${isBlocked ? 'text-[#FF6B35]' : ''}`}
                                title={isBlocked ? "Разблокировать" : "Заблокировать"}
                            >
                               <svg width="19" height="19" viewBox="0 0 19 19" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M9.25 17.3438C7.1034 17.3438 5.04473 16.491 3.52685 14.9731C2.00898 13.4553 1.15625 11.3966 1.15625 9.25C1.15625 7.1034 2.00898 5.04473 3.52685 3.52685C5.04473 2.00898 7.1034 1.15625 9.25 1.15625C11.3966 1.15625 13.4553 2.00898 14.9731 3.52685C16.491 5.04473 17.3438 7.1034 17.3438 9.25C17.3438 11.3966 16.491 13.4553 14.9731 14.9731C13.4553 16.491 11.3966 17.3438 9.25 17.3438ZM9.25 18.5C11.7033 18.5 14.056 17.5254 15.7907 15.7907C17.5254 14.056 18.5 11.7033 18.5 9.25C18.5 6.79675 17.5254 4.44397 15.7907 2.70926C14.056 0.974551 11.7033 0 9.25 0C6.79675 0 4.44397 0.974551 2.70926 2.70926C0.974551 4.44397 0 6.79675 0 9.25C0 11.7033 0.974551 14.056 2.70926 15.7907C4.44397 17.5254 6.79675 18.5 9.25 18.5Z" fill="#707991"/>
<path d="M15.4856 3.01434C15.3993 2.92776 15.2967 2.85907 15.1837 2.8122C15.0708 2.76534 14.9497 2.74121 14.8274 2.74121C14.7051 2.74121 14.584 2.76534 14.4711 2.8122C14.3581 2.85907 14.2555 2.92776 14.1692 3.01434L3.01288 14.1706C2.92644 14.2571 2.85787 14.3597 2.81109 14.4726C2.76431 14.5856 2.74023 14.7066 2.74023 14.8289C2.74023 14.9511 2.76431 15.0722 2.81109 15.1851C2.85787 15.298 2.92644 15.4006 3.01288 15.4871C3.18745 15.6617 3.42422 15.7597 3.6711 15.7597C3.79334 15.7597 3.91439 15.7357 4.02733 15.6889C4.14027 15.6421 4.24288 15.5735 4.32932 15.4871L15.4856 4.33079C15.5722 4.24443 15.6409 4.14183 15.6878 4.02888C15.7346 3.91594 15.7588 3.79485 15.7588 3.67256C15.7588 3.55028 15.7346 3.42919 15.6878 3.31624C15.6409 3.2033 15.5722 3.1007 15.4856 3.01434Z" fill="#707991"/>
</svg>


                            </button>
                        </div>
                    </div>

                    {/* Chat Messages */}
                    <div 
                        ref={chatContainerRef}
                        onScroll={handleScroll}
                        className="flex-1 bg-[#FF6B35B2] p-4 overflow-y-auto flex flex-col relative gap-4 [&::-webkit-scrollbar]:w-2 [&::-webkit-scrollbar-track]:bg-transparent [&::-webkit-scrollbar-thumb]:bg-[#FF6B35] [&::-webkit-scrollbar-thumb]:rounded-full scrollbar-thin scrollbar-color-[#FF6B35_transparent] min-h-[600px] md:min-h-0"
                    >
                        <div className="mt-auto flex flex-col gap-4">
                        {messageRows.map((row) => {
                          if (row.type === 'date') {
                            return (
                              <div key={row.id} className="flex justify-center my-2">
                                  <span className="bg-[#00000020] text-white text-xs px-3 py-1 rounded-full">{row.label}</span>
                              </div>
                            );
                          }

                          const message = row.message;
                          const isOutgoing = isOutgoingMessage(message, currentUserId);
                          const timeLabel = message.time || formatMessageTime(message.createdAt);
                          const showLike = !isOutgoing && message.id === firstIncomingId;

                          return (
                            <div key={message.id} className={`flex ${isOutgoing ? 'justify-end' : 'justify-start'}`}>
                                <div
                                  className={`${isOutgoing ? 'bg-[#E0FFD6] rounded-[12px_12px_0_12px]' : 'bg-white rounded-[12px_12px_12px_0]'} p-2 max-w-[70%] shadow-sm${isOutgoing ? '' : ' relative'}`}
                                >
                                    <p className="text-sm text-[#2C2C2C] mb-1 break-words">{message.text || ''}</p>
                                    <div className="flex justify-end items-center gap-1">
                                        {showLike && (
                                            <button 
                                                onClick={() => setIsLiked(!isLiked)}
                                                className="border-none bg-transparent p-0 cursor-pointer flex items-center"
                                            >
                                                <i className={`bi ${isLiked ? 'bi-heart-fill text-[#FF0000]' : 'bi-heart text-[#999]'} text-xs mr-1`}></i>
                                            </button>
                                        )}
                                        <span className={`text-[10px] ${isOutgoing ? 'text-[#55AA55]' : 'text-[#999]'}`}>{timeLabel}</span>
                                        <i className={`bi ${isOutgoing ? (message.isRead ? 'bi-check2-all text-blue-500' : 'bi-check2-all text-[#55AA55]') : 'bi-check2 text-[#999]'} text-xs`}></i>
                                    </div>
                                </div>
                            </div>
                          );
                        })}
                        </div>
                    </div>

                    {/* Input Area */}
                    <div className="p-4 bg-[#FF6B35B2] flex items-center justify-center">
                        <div className="w-full bg-white rounded-[20px] px-3 py-2 flex items-center gap-2 shadow-sm">
                            <button className="text-[#999] text-xl bg-transparent border-none cursor-pointer hover:text-[#666] flex items-center justify-center p-1">
                                <i className="bi bi-emoji-smile"></i>
                            </button>
                            <input 
                                type="text" 
                                placeholder={isBlocked ? "Пользователь заблокирован, вы не можете отправлять ему сообщения" : "Напишите сообщение..."} 
                                className="flex-1 border-none outline-none text-sm text-[#333] h-full"
                                value={messageText}
                                onChange={(e) => setMessageText(e.target.value)}
                                onKeyDown={(e) => {
                                  if (e.key === 'Enter') {
                                    e.preventDefault();
                                    handleSendMessage();
                                  }
                                }}
                                disabled={isBlocked}
                            />
                            <div className="flex items-center gap-2">
                                <button
                                    className="bg-transparent border-none cursor-pointer hover:opacity-80 flex items-center justify-center p-1"
                                    title="Прикрепить файл"
                                >
                                    <svg width="15" height="18" viewBox="0 0 15 18" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M5.60619 16.1469C5.03775 16.785 4.24042 17.1722 3.38959 17.2235C2.53877 17.2748 1.70415 16.9859 1.06934 16.4204C0.43453 15.8548 0.0515319 15.059 0.00460027 14.2079C-0.0423314 13.3568 0.250648 12.5202 0.819086 11.8822L8.53496 3.22121C8.87602 2.83837 9.35442 2.60601 9.86492 2.57524C10.3754 2.54446 10.8762 2.71781 11.2571 3.05713C11.638 3.39645 11.8678 3.87396 11.8959 4.38461C11.9241 4.89525 11.7483 5.39721 11.4072 5.78004L5.40599 12.5164C5.2923 12.644 5.13283 12.7214 4.96267 12.7317C4.7925 12.7419 4.62558 12.6842 4.49862 12.571C4.37166 12.4579 4.29506 12.2988 4.28567 12.1286C4.27628 11.9583 4.33488 11.791 4.44857 11.6634L10.4498 4.9271C10.5635 4.79949 10.6221 4.63217 10.6127 4.46195C10.6033 4.29174 10.5267 4.13257 10.3998 4.01946C10.2728 3.90635 10.1059 3.84857 9.9357 3.85883C9.76554 3.86908 9.60607 3.94654 9.49238 4.07415L1.77651 12.7351C1.60763 12.9247 1.47755 13.1455 1.3937 13.3849C1.30985 13.6243 1.27387 13.8777 1.28781 14.1306C1.30176 14.3834 1.36535 14.6308 1.47496 14.8585C1.58458 15.0863 1.73806 15.29 1.92666 15.458C2.11525 15.6261 2.33527 15.7551 2.57413 15.8378C2.813 15.9205 3.06604 15.9552 3.31881 15.9399C3.57158 15.9247 3.81913 15.8598 4.04733 15.749C4.27552 15.6381 4.47989 15.4835 4.64877 15.294L12.3646 6.63299C12.9331 5.99492 13.2261 5.15833 13.1791 4.30726C13.1322 3.45618 12.7492 2.66034 12.1144 2.0948C11.4796 1.52926 10.645 1.24036 9.79414 1.29164C8.94331 1.34293 8.14598 1.7302 7.57754 2.36826L1.5763 9.10457C1.46262 9.23219 1.30315 9.30964 1.13299 9.3199C0.962821 9.33016 0.795897 9.27238 0.668935 9.15927C0.541973 9.04616 0.465373 8.88699 0.455986 8.71678C0.4466 8.54656 0.505197 8.37924 0.618884 8.25163L6.62012 1.51532C7.41593 0.622026 8.5322 0.0798451 9.72335 0.00804742C10.9145 -0.0637499 12.083 0.340716 12.9717 1.13247C13.8604 1.92422 14.3966 3.03841 14.4623 4.22991C14.528 5.42142 14.1179 6.59264 13.3221 7.48593L5.60619 16.1469Z" fill="#707991"/>
</svg>
                                </button>
                                <button
                                    onClick={handleSendMessage}
                                    className="bg-transparent border-none cursor-pointer hover:opacity-80 flex items-center justify-center p-1"
                                    disabled={isBlocked}
                                >
                                    <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M12.8141 12.1971L5.2821 13.4531C5.19551 13.4675 5.11425 13.5045 5.04649 13.5604C4.97873 13.6162 4.92686 13.6889 4.8961 13.7711L2.2991 20.7281C2.0511 21.3681 2.7201 21.9781 3.3341 21.6711L21.3341 12.6711C21.4588 12.6088 21.5636 12.5131 21.6369 12.3946C21.7102 12.276 21.7491 12.1394 21.7491 12.0001C21.7491 11.8607 21.7102 11.7241 21.6369 11.6056C21.5636 11.4871 21.4588 11.3913 21.3341 11.3291L3.3341 2.32908C2.7201 2.02208 2.0511 2.63308 2.2991 3.27208L4.8971 10.2291C4.92772 10.3115 4.97952 10.3844 5.04729 10.4404C5.11506 10.4964 5.1964 10.5335 5.2831 10.5481L12.8151 11.8031C12.8615 11.8112 12.9035 11.8354 12.9337 11.8714C12.964 11.9075 12.9806 11.953 12.9806 12.0001C12.9806 12.0471 12.964 12.0927 12.9337 12.1287C12.9035 12.1648 12.8615 12.189 12.8151 12.1971H12.8141Z" fill="#D8B28B"/>
</svg>
                                </button>
                            </div>
                        </div>
                    </div>
                </div>
            </div>
        </div>
      </main>

      {/* Search Modal */}
      {showSearchModal && (
        <div className="fixed inset-0 bg-black/50 flex justify-center items-center z-50">
            <div className="bg-[#FFF9F2] p-8 rounded-[20px] w-[520px] text-center shadow-lg relative">
                <h3 className="text-xl font-bold text-[#2C2C2C] mb-6 leading-snug">
                    Поиск по сообщениям
                </h3>
                <div className="bg-white rounded-[12px] h-[56px] flex items-center px-4 shadow-sm border border-[#E5E5E5]">
                    <i className="bi bi-search text-[#808080] text-[20px] mr-4"></i>
                    <input
                        type="text"
                        value={searchQuery}
                        onChange={(e) => setSearchQuery(e.target.value)}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter') {
                            e.preventDefault();
                            setShowSearchModal(false);
                          }
                        }}
                        placeholder="Введите слово для поиска"
                        className="flex-grow h-full outline-none text-[#1A1A1A] text-[16px] font-tt-norms placeholder-[#808080]"
                    />
                </div>
                <div className="flex justify-center gap-4 mt-6">
                    <button 
                        onClick={() => setSearchQuery('')}
                        className="bg-transparent border border-[#E0E0E0] text-[#2C2C2C] px-6 py-2 rounded-xl text-lg font-medium cursor-pointer hover:bg-gray-50 transition-colors"
                    >
                        Сбросить
                    </button>
                    <button 
                        onClick={() => setShowSearchModal(false)}
                        className="bg-[#FF855F] text-white px-6 py-2 rounded-xl text-lg font-medium border-none cursor-pointer hover:opacity-90 transition-opacity"
                    >
                        Закрыть
                    </button>
                </div>
            </div>
        </div>
      )}

      {/* Block Modal */}
      {showBlockModal && (
        <div className="fixed inset-0 bg-black/50 flex justify-center items-center z-50">
            <div className="bg-[#FFF9F2] p-8 rounded-[20px] w-[400px] text-center shadow-lg relative">
                <h3 className="text-xl font-bold text-[#2C2C2C] mb-8 leading-snug whitespace-pre-line">
                    {isBlocked 
                        ? 'Действительно хочешь\nразблокировать пользователя?' 
                        : 'Действительно хочешь\nзаблокировать пользователя?'}
                </h3>
                <div className="flex justify-center gap-4">
                    <button 
                        onClick={handleBlockUser}
                        className="bg-[#FF855F] text-white px-8 py-2 rounded-xl text-lg font-medium border-none cursor-pointer hover:opacity-90 transition-opacity"
                    >
                        Да
                    </button>
                    <button 
                        onClick={() => setShowBlockModal(false)}
                        className="bg-transparent border border-[#E0E0E0] text-[#2C2C2C] px-8 py-2 rounded-xl text-lg font-medium cursor-pointer hover:bg-gray-50 transition-colors"
                    >
                        Нет
                    </button>
                </div>
            </div>
        </div>
      )}

      <Footer />
    </div>
  );
}

export default Chats;









import React, { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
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
import Header_Chats from '../../components/Header_Chats';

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
const API_BASE = process.env.REACT_APP_API_BASE || 'http://127.0.0.1:7031';
const MESSENGER_API_BASE = process.env.REACT_APP_MESSENGER_API_BASE || 'http://127.0.0.1:7032';
const NOTIFICATION_API_BASE = process.env.REACT_APP_NOTIFICATION_API_BASE || 'http://127.0.0.1:7033';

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
  const [isLiked, setIsLiked] = useState(true);
  const [showBlockModal, setShowBlockModal] = useState(false);
  const [chatItems, setChatItems] = useState([]);
  const [selectedChat, setSelectedChat] = useState(null);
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

        if (!isActive) return;
        setChatItems(chatsFromApi);
        setSelectedChat(pendingChat || chatsFromApi[0] || null);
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
        const response = await fetch(`${MESSENGER_API_BASE}/api/conversations/${conversationId}/messages`, {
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
              createdAt: message.createdAt
            }))
          : [];

        if (!isActive) return;

        setMessagesByChatId((prev) => ({
          ...prev,
          [conversationId]: mapped
        }));

        if (mapped.length > 0) {
          const lastMessage = mapped[mapped.length - 1];
          setChatItems((prev) => prev.map((chat) => (
            chat.id === conversationId
              ? { ...chat, message: buildMessagePreview(lastMessage.text, lastMessage.senderId, currentUserId, chat.name), time: formatChatTime(lastMessage.createdAt) }
              : chat
          )));
        }
      } catch (error) {
        console.error('Messages load error:', error);
      }
    };

    loadMessages();

    return () => {
      isActive = false;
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
              createdAt: message.createdAt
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
          createdAt: message.createdAt
        };

        const newChat = {
          ...selectedChat,
          id: conversationId,
          isBackend: true,
          isPending: false,
          message: buildMessagePreview(mappedMessage.text, mappedMessage.senderId, currentUserId, selectedChat.name),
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
          return [newChat, ...next];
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
        createdAt: message.createdAt
      };

      setMessagesByChatId((prev) => {
        const current = prev[selectedChat.id] || [];
        return {
          ...prev,
          [selectedChat.id]: [...current, mappedMessage]
        };
      });

      setChatItems((prev) => prev.map((chat) => (
        chat.id === selectedChat.id
          ? { ...chat, message: buildMessagePreview(mappedMessage.text, mappedMessage.senderId, currentUserId, selectedChat.name), time: formatChatTime(mappedMessage.createdAt) }
          : chat
      )));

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

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Chats />
      <main className="flex-1 py-6 px-4 flex justify-center">
        <div className="max-w-[1100px] w-full relative">
            <div className="mb-3">
                <button onClick={() => navigate(-1)} className="text-[#333] no-underline flex items-center gap-2 text-sm font-medium hover:opacity-70 bg-transparent border-none cursor-pointer p-0">
                    <i className="bi bi-arrow-left"></i> Назад
                </button>
            </div>

            <div className="flex h-[600px] gap-5">
                {/* Sidebar */}
                <div className="w-[320px] flex flex-col bg-white rounded-2xl overflow-hidden shadow-sm border-2 border-[#D1D1D1]">
                    <div className="p-3 flex items-center gap-2 border-b border-[#E0E0E0]">
                        <button className="text-[#999] text-xl bg-transparent border-none cursor-pointer">
                            
                        </button>
                        <div className="flex-1 relative">
                            <i className="bi bi-search absolute left-3 top-1/2 -translate-y-1/2 text-[#999]"></i>
                            <input 
                                type="text" 
                                placeholder="Поиск" 
                                className="w-full pl-10 pr-4 py-2 rounded-full bg-[#EFEFEF] border-none text-sm outline-none"
                            />
                        </div>
                    </div>

                    <div className="flex-1 overflow-y-auto">
                        {chatItems.map(chat => {
                            const unreadCount = chat.isBackend
                              ? (unreadByConversation[chat.id] || 0)
                              : (chat.unread || 0);
                            return (
                            <div 
                                key={chat.id} 
                                onClick={() => setSelectedChat(chat)}
                                className={`flex items-center gap-3 p-3 cursor-pointer transition-colors ${selectedChat?.id === chat.id ? 'bg-[#E0E0E0]': 'hover:bg-[#EFEFEF]'}`}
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
                <div className="flex-1 flex flex-col bg-white rounded-2xl overflow-hidden shadow-sm border-2 border-[#D1D1D1]">
                    {/* Chat Header */}
                    <div className="h-[60px] border-b border-[#E0E0E0] flex items-center justify-between px-5 bg-white">
                        <div className="flex items-center gap-3">
                            <img src={selectedAvatar} alt={selectedName} className="w-10 h-10 rounded-full object-cover" />
                            <div>
                                <h3 className="text-sm font-bold text-[#2C2C2C]">{selectedName}</h3>
                                <p className="text-xs text-[#999]">был в сети 5 минут назад</p>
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
                                className="bg-transparent border-none cursor-pointer hover:text-[#FF6B35]"
                                title="Заблокировать"
                            >
                                <i className="bi bi-slash-circle"></i>
                            </button>
                        </div>
                    </div>

                    {/* Chat Messages */}
                    <div className="flex-1 bg-[#FF6B35B2] p-4 overflow-y-auto flex flex-col justify-end gap-4 relative">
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
                                  className={`${isOutgoing ? 'bg-[#E0FFD6] rounded-[12px_12px_0_12px]' : 'bg-white rounded-[12px_12px_12px_0]'} p-3 max-w-[70%] shadow-sm${isOutgoing ? '' : ' relative'}`}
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
                                        <i className={`bi ${isOutgoing ? 'bi-check2-all text-[#55AA55]' : 'bi-check2 text-[#999]'} text-xs`}></i>
                                    </div>
                                </div>
                            </div>
                          );
                        })}
                    </div>

                    {/* Input Area */}
                    <div className="p-4 bg-white border-t border-[#E0E0E0] flex items-center gap-3">
                        <button className="text-[#999] text-xl bg-transparent border-none cursor-pointer hover:text-[#666]">
                            <i className="bi bi-emoji-smile"></i>
                        </button>
                        <input 
                            type="text" 
                            placeholder={isBlocked ? "Пользователь заблокирован, вы не можете отправлять ему сообщения" : "Сообщение..."} 
                            className="flex-1 border-none outline-none text-sm text-[#333]"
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
                        <button
                            onClick={handleSendMessage}
                            className="text-[#FF7A50] text-xl bg-transparent border-none cursor-pointer hover:text-[#F4511E]"
                            disabled={isBlocked}
                        >
                            <i className="bi bi-send-fill"></i>
                        </button>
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
                <h3 className="text-xl font-bold text-[#2C2C2C] mb-8 leading-snug">
                    Действительно хочешь<br/>заблокировать пользователя?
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









import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Вова from './Вова.jpg'
import Котеры from './Котеры.jpg'
import Оля from './Оля.jpg'
import Машуля from './Машуля.jpg'
import Союз_кистей_и_мысли from './Союз_кистей_и_мысли.jpg'
import Книги_это_любовь from './Книги_это_любовь.jpg'
import Настя from './Настя.jpg'
import фото from './фото.jpg'
import Header_Chats from '../../components/Header_Chats';

const chats = [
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

function Chats() {
  const [isLiked, setIsLiked] = useState(true);
  const [showBlockModal, setShowBlockModal] = useState(false);
  const [selectedChat, setSelectedChat] = useState(chats.find(c => c.name === 'Владимир') || chats[2]);

  const handleBlockUser = async () => {
    try {
        const token = localStorage.getItem('token');
        // В реальном приложении здесь должен быть ID пользователя, с которым открыт чат.
        // Для демонстрации используем заглушку или ID "Владимира" если бы он был известен.
        const userIdToBlock = selectedChat.id === 3 ? "00000000-0000-0000-0000-000000000000" : "dummy-id"; 

        if (token) {
            await fetch(`/api/likes/blacklist/${userIdToBlock}`, {
                method: 'POST',
                headers: {
                    'Authorization': `Bearer ${token}`
                }
            });
        }
        setShowBlockModal(false);
        // Здесь можно добавить логику удаления чата из списка или перенаправления
        console.log("Пользователь заблокирован");
    } catch (error) {
        console.error("Ошибка блокировки:", error);
    }
  };

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Chats />
      <main className="flex-1 py-6 px-4 flex justify-center">
        <div className="max-w-[1100px] w-full relative">
            <div className="mb-3">
                <Link to="/" className="text-[#333] no-underline flex items-center gap-2 text-sm font-medium hover:opacity-70">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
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
                        {chats.map(chat => (
                            <div 
                                key={chat.id} 
                                onClick={() => setSelectedChat(chat)}
                                className={`flex items-center gap-3 p-3 cursor-pointer transition-colors ${selectedChat.id === chat.id ? 'bg-[#E0E0E0]': 'hover:bg-[#EFEFEF]'}`}
                            >
                                <img src={chat.avatar} alt={chat.name} className="w-10 h-10 rounded-full object-cover" />
                                <div className="flex-1 min-w-0">
                                    <div className="flex justify-between items-baseline mb-1">
                                        <h3 className="text-sm font-bold text-[#2C2C2C] truncate">{chat.name}</h3>
                                        <span className="text-xs text-[#999]">{chat.time}</span>
                                    </div>
                                    <div className="flex justify-between items-center">
                                        <p className="text-xs text-[#666] truncate pr-2">{chat.message}</p>
                                        {chat.unread && (
                                            <span className="bg-[#4CD964] text-white text-[10px] font-bold px-1.5 py-0.5 rounded-full min-w-[18px] text-center">
                                                {chat.unread}
                                            </span>
                                        )}
                                    </div>
                                </div>
                            </div>
                        ))}
                    </div>
                </div>

                {/* Chat Area */}
                <div className="flex-1 flex flex-col bg-white rounded-2xl overflow-hidden shadow-sm border-2 border-[#D1D1D1]">
                    {/* Chat Header */}
                    <div className="h-[60px] border-b border-[#E0E0E0] flex items-center justify-between px-5 bg-white">
                        <div className="flex items-center gap-3">
                            <img src={selectedChat.avatar} alt={selectedChat.name} className="w-10 h-10 rounded-full object-cover" />
                            <div>
                                <h3 className="text-sm font-bold text-[#2C2C2C]">{selectedChat.name}</h3>
                                <p className="text-xs text-[#999]">был в сети 5 минут назад</p>
                            </div>
                        </div>
                        <div className="flex gap-4 text-[#999] text-lg">
                            <button className="bg-transparent border-none cursor-pointer hover:text-[#333]"><i className="bi bi-search"></i></button>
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
                        {/* Demo messages work best for Vladimir, kept as demo for all for now, but name/avatar changes */}
                        
                        <div className="flex justify-center my-2">
                            <span className="bg-[#00000020] text-white text-xs px-3 py-1 rounded-full">1 декабря 2025 год</span>
                        </div>

                        <div className="flex justify-start">
                            <div className="bg-white rounded-[12px_12px_12px_0] p-3 max-w-[70%] shadow-sm relative">
                                <p className="text-sm text-[#2C2C2C] mb-1">Привет! Давай сходим сегодня в кино?</p>
                                <div className="flex justify-end items-center gap-1">
                                    <button 
                                        onClick={() => setIsLiked(!isLiked)}
                                        className="border-none bg-transparent p-0 cursor-pointer flex items-center"
                                    >
                                        <i className={`bi ${isLiked ? 'bi-heart-fill text-[#FF0000]' : 'bi-heart text-[#999]'} text-xs mr-1`}></i>
                                    </button>
                                    <span className="text-[10px] text-[#999]">18:12</span>
                                    <i className="bi bi-check2 text-[#999] text-xs"></i>
                                </div>
                            </div>
                        </div>

                        <div className="flex justify-end">
                            <div className="bg-[#E0FFD6] rounded-[12px_12px_0_12px] p-3 max-w-[70%] shadow-sm">
                                <p className="text-sm text-[#2C2C2C] mb-1">Привет</p>
                                <div className="flex justify-end items-center gap-1">
                                    <span className="text-[10px] text-[#55AA55]">18:15</span>
                                    <i className="bi bi-check2-all text-[#55AA55] text-xs"></i>
                                </div>
                            </div>
                        </div>

                        <div className="flex justify-end">
                            <div className="bg-[#E0FFD6] rounded-[12px_12px_0_12px] p-3 max-w-[70%] shadow-sm">
                                <p className="text-sm text-[#2C2C2C] mb-1">Я с радостью. Сегодня в 18:00? 😊</p>
                                <div className="flex justify-end items-center gap-1">
                                    <span className="text-[10px] text-[#55AA55]">18:16</span>
                                    <i className="bi bi-check2-all text-[#55AA55] text-xs"></i>
                                </div>
                            </div>
                        </div>
                    </div>

                    {/* Input Area */}
                    <div className="p-4 bg-white border-t border-[#E0E0E0] flex items-center gap-3">
                        <button className="text-[#999] text-xl bg-transparent border-none cursor-pointer hover:text-[#666]">
                            <i className="bi bi-emoji-smile"></i>
                        </button>
                        <input 
                            type="text" 
                            placeholder="Сообщение..." 
                            className="flex-1 border-none outline-none text-sm text-[#333]"
                        />
                        <button className="text-[#FF7A50] text-xl bg-transparent border-none cursor-pointer hover:text-[#F4511E]">
                            <i className="bi bi-send-fill"></i>
                        </button>
                    </div>
                </div>
            </div>
        </div>
      </main>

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

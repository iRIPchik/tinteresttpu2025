import React, { useEffect, useState, useRef } from 'react';
import './Notifications.css';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

export default function Notifications(){
  const [likes, setLikes] = useState([]);
  const [open, setOpen] = useState(false);
  const polling = useRef(null);

  useEffect(()=>{
    fetchList();
    polling.current = window.setInterval(fetchList, 8000);
    return ()=>{ if(polling.current) window.clearInterval(polling.current); };
  },[]);

  async function fetchList(){
    try{
      const res = await fetch('/api/likes/likes-me', { credentials: 'include' });
      if(!res.ok) return;
      const data = await res.json();
      setLikes(data || []);
    }catch(e){ console.warn('notifications fetch', e); }
  }

  async function likeBack(userId){
    try{
      const res = await fetch(`/api/likes/${userId}`, { method: 'POST', credentials: 'include' });
      if(!res.ok) return;
      const json = await res.json();
      setLikes((s)=>s.filter(u=> (u.Id || u.id) !== userId));
      if(json.isMutual){
        alert('Это взаимно — вы теперь в друзьях!');
      }
    }catch(e){ console.warn('like back', e); }
  }

  return (
    <div className="notif-root">
      <button className="notif-toggle" onClick={()=>setOpen(o=>!o)} aria-label="notifications">
        {/* Новый колокольчик с "дном" */}
        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
          <path d="M12 22c1.1 0 2-.9 2-2h-4a2 2 0 0 0 2 2z" fill="#2A2422"/>
          <path d="M18 16v-5a6 6 0 1 0-12 0v5l-1.7 1.7A1 1 0 0 0 5 20h14a1 1 0 0 0 .7-1.7L18 16z" stroke="#2A2422" strokeWidth="1.2" fill="none"/>
        </svg>
        {likes.length>0 && <span className="notif-count">{likes.length}</span>}
      </button>

      {open && (
        <div className="w-[250px] notif-dropdown notif-dropdown-center">
          <div className="font-bold text-[16px]  pl-2 text-[#2A2422]">Новые симпатии</div>
          {likes.length===0 && <div className="text-[14px] notif-empty">Нет новых симпатий</div>}
          {likes.map(u=> (
            <div className="notif-item" key={u.Id || u.id}>
              <img src={resolveAvatarUrl(u.AvatarUrl || u.avatar)} onError={withAvatarFallback()} alt={u.Nickname || u.nickname} className="notif-avatar" />
              <div className="notif-meta">
                <div className="notif-name">{u.FirstName || u.firstName || u.Nickname || u.nickname}</div>
                <div className="notif-bio">{u.Bio || u.bio || ''}</div>
              </div>
              <div className="notif-actions">
                <button className="notif-like" onClick={()=>likeBack(u.Id || u.id)} aria-label="like back">❤</button>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

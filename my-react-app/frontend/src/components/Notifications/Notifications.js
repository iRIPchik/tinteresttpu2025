import React, { useEffect, useState, useRef } from 'react';
import './Notifications.css';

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
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg"><path d="M15 17h5l-1.405-1.405A2.032 2.032 0 0118 14.158V11c0-3.07-1.64-5.64-4.5-6.32V4a1.5 1.5 0 10-3 0v.68C7.64 5.36 6 7.93 6 11v3.159c0 .538-.214 1.055-.595 1.436L4 17h5" stroke="#2A2422" strokeWidth="1.2" strokeLinecap="round" strokeLinejoin="round"/></svg>
        {likes.length>0 && <span className="notif-count">{likes.length}</span>}
      </button>

      {open && (
        <div className="notif-dropdown">
          <div className="notif-title">Новые симпатии</div>
          {likes.length===0 && <div className="notif-empty">Нет новых симпатий</div>}
          {likes.map(u=> (
            <div className="notif-item" key={u.Id || u.id}>
              <img src={u.AvatarUrl || u.avatar || '/avatars/default-avatar.jpg'} alt={u.Nickname || u.nickname} className="notif-avatar" />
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

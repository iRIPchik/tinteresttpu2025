import React, { useEffect, useState } from 'react';
import { useParams } from 'react-router-dom';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

export default function UserProfile() {
  const { userId } = useParams();
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  useEffect(() => {
    setLoading(true);
    setError(null);
    setUser({
      name: 'Дарья Иванова',
      username: 'daria',
      birthdate: '22 года',
      profession: 'UX-дизайнер',
      city: 'Томск',
      mutualCount: 6,
      mutualCommon: 2,
      about: 'Люблю походы, настолки и уютные кофейни. Ищу единомышленников для совместных проектов.',
      tags: ['дизайн', 'кино', 'йога', 'путешествия'],
      avatarUrl: '/avatars/default-avatar.jpg',
      photos: []
    });
    setLoading(false);
  }, [userId]);

  if (loading) return <div>Загрузка...</div>;
  if (error) return <div>Ошибка: {error}</div>;
  if (!user) return <div>Пользователь не найден</div>;

  return (
    <div className="flex flex-col items-center min-h-screen bg-[#FFF8F5] py-8">
      <div className="bg-white rounded-2xl shadow-lg p-8 w-full max-w-2xl">
        <button className="mb-4 text-[#FF6B35] hover:underline" onClick={() => window.history.back()}>&larr; Назад</button>
        <div className="flex flex-col md:flex-row gap-8">
          <img src={resolveAvatarUrl(user.avatarUrl)} onError={withAvatarFallback()} alt={user.name} className="w-[180px] h-[180px] rounded-xl object-cover" />
          <div className="flex-1">
            <h2 className="text-2xl font-bold font-tt-norms text-[#2A2422]">{user.name}</h2>
            <div className="text-[#A36B5A] text-lg">@{user.username}</div>
            <div className="text-[#2A2422] mt-2">{user.birthdate} <br />{user.profession} | {user.city}</div>
            <div className="mt-2 text-[#2A2422] flex items-center">
              <span className="font-bold">{user.mutualCount}</span>&nbsp;единомышленников ({user.mutualCommon} общих)
            </div>
            <div className="mt-4">
              <div className="font-bold text-[#2A2422] mb-1">О себе</div>
              <div className="text-[#2A2422] whitespace-pre-line">{user.about}</div>
            </div>
            <div className="mt-4 flex flex-wrap gap-2">
              {user.tags && user.tags.map((tag, i) => (
                <span key={i} className="bg-[#FF6B35] text-white rounded-lg px-3 py-1 text-sm font-medium">{tag}</span>
              ))}
            </div>
          </div>
        </div>
        {user.photos && user.photos.length > 0 && (
          <div className="mt-6">
            <div className="font-bold text-[#2A2422] mb-2">Фотографии</div>
            <div className="flex gap-3">
              {user.photos.map((photo, i) => (
                <img key={i} src={photo} alt="Фото пользователя" className="w-[80px] h-[80px] rounded-lg object-cover" />
              ))}
            </div>
          </div>
        )}
      </div>
    </div>
  );
}

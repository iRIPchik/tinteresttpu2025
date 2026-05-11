import React, { useEffect } from 'react';
import { BrowserRouter as Router, Routes, Route } from 'react-router-dom';
import { primeFeedData } from './utils/feedPrefetch';
import { Home, Log_in, Registrations, Profile, EditProfile, Search, 
  NewQuestionnaire, Chats, Profile2 } from './pages';
import Feed from './pages/Feed/Feed';
import Sympathies from './pages/Sympathies/Sympathies';
import Header from './components/Header';
import UserProfile from './pages/UserProfile/UserProfile';
import UiPreview from './pages/UiPreview/UiPreview';

function App() {
  useEffect(() => {
    // Apply saved theme or system theme on mount
    const savedTheme = localStorage.getItem('theme');
    if (savedTheme) {
      document.documentElement.setAttribute('data-theme', savedTheme);
    } else {
      const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches;
      document.documentElement.setAttribute('data-theme', prefersDark ? 'dark' : 'light');
    }

    if (localStorage.getItem('token')) {
      primeFeedData();
    }
  }, []);

  return (
    <Router>
      <div className="App">
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/feed" element={<Feed />} />
          <Route path="/log_in" element={<Log_in />} />
          <Route path="/registrations" element={<Registrations />} />
          <Route path='/profile' element={<Profile/>}/>
          <Route path='/edit-profile' element={<EditProfile/>}/>
          <Route path='/search' element={<Search/>}/>
          <Route path='/new-questionnaire' element={<NewQuestionnaire/>}/>
          <Route path='/chats' element={<Chats/>}/>
          <Route path="/profile2" element={<Profile2 />} />
          <Route path="/sympathies" element={<Sympathies />} />
          <Route path="/Header_Reg" element={<Header authenticated={false} />} />
          <Route path='/Header_Que' element={<Header activeHref="/questionnaire" authenticated />}/>
          <Route path="/Header_Prof" element={<Header activeHref="/profile" authenticated />} />
          <Route path='/Header_Search' element={<Header activeHref="/search" authenticated />} />
          <Route path="/Header_Feed" element={<Header activeHref="/feed" authenticated />} />
          <Route path="/Header_Chats" element={<Header activeHref="/chats" authenticated />} />
          <Route path="/Header_Sympathies" element={<Header activeHref="/sympathies" authenticated />} />
          <Route path="/user/:userId" element={<UserProfile />} />
          <Route path="/ui-preview" element={<UiPreview />} />
        </Routes>
      </div>
    </Router>
  );
}

export default App;

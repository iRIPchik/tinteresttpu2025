import React, { useEffect } from 'react';
import { BrowserRouter as Router, Routes, Route } from 'react-router-dom';
import { primeFeedData } from './utils/feedPrefetch';
import { Home, Log_in, Registrations, Profile, EditProfile, Search, 
  NewQuestionnaire, QuestionnaireStep2, Chats, QuestionnaireStep3, QuestionnaireStep4, 
  QuestionnaireStep5, QuestionnaireStep6, QuestionnaireStep7, Profile2 } from './pages';
import Feed from './pages/Feed/Feed';
import Sympathies from './pages/Sympathies/Sympathies';
import Header_Reg from './components/Header_Reg/Header_Reg';
import Header_Que from './components/Header_Que/Header_Que';
import Header_Prof from './components/Header_Prof/Header_Prof';
import Header_Search from './components/Header_Search/Header_Search';
import Header_Feed from './components/Header_Feed/Header_Feed';
import Header_Chats from './components/Header_Chats/Header_Chats';
import Header_Sympathies from './components/Header_Sympathies/Header_Sympathies';
import UserProfile from './pages/UserProfile/UserProfile';
import UiPreview from './pages/UiPreview/UiPreview';

function App() {
  useEffect(() => {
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
          <Route path='/questionnaire-step-2' element={<QuestionnaireStep2/>}/>
          <Route path='/chats' element={<Chats/>}/>
          <Route path='/questionnaire-step-3' element={<QuestionnaireStep3/>}/>
          <Route path='/questionnaire-step-4' element={<QuestionnaireStep4/>}/>
          <Route path='/questionnaire-step-5' element={<QuestionnaireStep5/>}/>
          <Route path='/questionnaire-step-6' element={<QuestionnaireStep6/>}/>
          <Route path='/questionnaire-step-7' element={<QuestionnaireStep7/>}/>
          <Route path="/profile2" element={<Profile2 />} />
          <Route path="/sympathies" element={<Sympathies />} />
          <Route path="/Header_Reg" element={<Header_Reg />} />
          <Route path='/Header_Que' element={<Header_Que/>}/>
          <Route path="/Header_Prof" element={<Header_Prof />} />
          <Route path='/Header_Search' element={<Header_Search />} />
          <Route path="/Header_Feed" element={<Header_Feed />} />
          <Route path="/Header_Chats" element={<Header_Chats />} />
          <Route path="/Header_Sympathies" element={<Header_Sympathies />} />
          <Route path="/user/:userId" element={<UserProfile />} />
          <Route path="/ui-preview" element={<UiPreview />} />
        </Routes>
      </div>
    </Router>
  );
}

export default App;

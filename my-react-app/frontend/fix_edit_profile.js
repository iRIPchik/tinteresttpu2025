const fs = require('fs');

let path = 'src/pages/EditProfile/EditProfile.js';
let content = fs.readFileSync(path, 'utf8');

// The block to replace:
const oldBlock = `<div className="profile-details edit-profile-details">\r
                       <span className="bg-transparent border-b border-transparent w-full ">\r
                          {username.startsWith('@') ? username.slice(1) : username}\r
                       </span>\r
                   </div>\r
                </div>`;

const newBlock = `<div className="profile-details edit-profile-details">\r
                {/* Name & Handle */}\r
                <div>\r
                   <div className="flex gap-2 pt-8">\r
                       <input \r
                           type="text"\r
                           value={firstName + ' ' + lastName} \r
                           onChange={(e) => {\r
                               const parts = e.target.value.split(' ');\r
                               setFirstName(parts[0] || '');\r
                               setLastName(parts.slice(1).join(' ') || '');\r
                           }}\r
                           className="text-[30px] font-bold leading-none text-[#1A1A1A] bg-transparent border-none outline-none p-0 w-full"\r
                           placeholder="Имя Фамилия"\r
                       />\r
                   </div>\r
                   <div className="flex items-center text-[#645D59] text-[18px] font-medium gap-1 w-full relative">\r
                       <span className="text-[#645D59]">@</span>\r
                       <input \r
                           type="text"\r
                           value={username.replace(/^@/, '')}\r
                           onChange={(e) => setUsername(e.target.value)}\r
                           className="bg-transparent border-none outline-none text-[#645D59] p-0 w-full"\r
                           placeholder="username" \r
                       />\r
                   </div>\r
                </div>`;

content = content.replace(oldBlock, newBlock);
fs.writeFileSync(path, content);
console.log('Fixed Name & Handle block');

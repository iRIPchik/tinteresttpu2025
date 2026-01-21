module.exports = {
  content: [
    "./src/**/*.{js,jsx,ts,tsx}",
  ],
  theme: {
    extend: {
      fontFamily: {
        'tt-norms': ['TT Norms Pro', 'sans-serif'],
        'highway': ['PF Highway Sans Pro', 'Arial', 'sans-serif'],
      },
      fontWeight: {
        'highway-light': 300,
        'highway-regular': 400,
        'highway-medium': 500,
        'highway-bold': 700,
      },
      height: {
        'app-logo': '380px',
      },
      width: {
        'app-logo': '466px',
      },
      objectPosition: {
        'app-logo': 'contain',
      },
    },
  },
  plugins: [],
}
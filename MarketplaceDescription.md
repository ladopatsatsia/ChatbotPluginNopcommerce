# AI Store Assistant (Powered by Google Gemini)

**Short Description:**
Transform your nopCommerce store with a smart, conversational AI Assistant powered by Google Gemini 2.5 Flash. Instantly answer customer questions and dynamically recommend your products with interactive product cards inside the chat.

---

## Full Description

Welcome to the future of e-commerce customer support. The **AI Store Assistant** is an advanced, fully-integrated chatbot designed exclusively for nopCommerce. Instead of relying on generic AI, this plugin uses **RAG (Retrieval-Augmented Generation)** to deeply understand your specific store data. It knows your products, it knows your categories, and it knows your brands.

When customers ask questions, the AI Assistant doesn't just reply with text—it actively searches your catalog and returns **Interactive Product Cards** directly within the chat interface, leading to higher engagement and immediate sales conversions.

### 🌟 Key Features

*   **Google Gemini 2.5 Integration:** Powered by the blazingly fast `gemini-2.5-flash` model, ensuring near-instantaneous responses with profound contextual reasoning.
*   **Store-Aware Intelligence (RAG Engine):** The bot dynamically synchronizes with your nopCommerce background data. It knows product availability, exact pricing, distinct brands, and category trees.
*   **Interactive Product Cards:** Unlike basic text bots, when a customer asks *"Show me some red shoes"*, the assistant embeds clickable, rich product cards (image, title, price, "View Product" button) right into the conversation flow.
*   **Custom Knowledge Base:** Want the bot to know your shipping guidelines, return policy, or physical store hours? Simply paste your text into the "Manual Learning" section in the admin panel, and the AI will memorize it.
*   **Fully Customizable UI:** Match the chat widget perfectly to your brand. Customize the theme accent color, bot name, welcome text, and input placeholders without touching any CSS.
*   **Multi-Language Ready:** By tweaking the "System Instructions" prompt, you can configure the bot to answer in any language you operate in, or dynamically adapt to the user's language.
*   **Secure & Lightweight:** Uses your own private Google Gemini API key. Chat history is stored locally in the customer's browser session to reduce server database load.

---

### ⚙️ How It Works (Architecture)

1.  **User Inquiry:** A customer opens the chat widget and types a question.
2.  **Context Building:** The plugin's background service intercepts the message and fetches your store's recent catalog snapshot (Categories, Manufacturers, Featured Products).
3.  **AI Processing:** The user's query, combined with your Store Catalog and Custom Knowledge base, is sent to the Google Gemini API using structured `systemInstructions`.
4.  **Smart Rendering:** The AI processes the intent. If the user is looking for a specific item, the AI returns the precise Product IDs. Our engine then intercepts these IDs and injects actual Razor-rendered Product Components into the DOM.

---

### 📋 Prerequisites & Requirements
To ensure the plugin runs smoothly, you will need the following:
*   nopCommerce Version: **4.70.x** (or specify your supported versions).
*   **Google AI API Key:** A free or paid API key from Google AI Studio ([aistudio.google.com](https://aistudio.google.com/)). This runs the Gemini LLM.
*   **Plugin License Key:** A valid Subscription token from the plugin author (issued via Lemon Squeezy) to validate and activate the plugin on your store's domain.

---

### 🚀 Installation & Setup Guide

**Step 1: Install the Plugin**
1. Upload the plugin archive from the nopCommerce admin area: `Configuration -> Local plugins -> Upload plugin or theme`.
2. Scroll down through the list of plugins to find **AI Chatbot (Gemini)**.
3. Click the **Install** button. Restart the application when prompted.

**Step 2: Activate Your License**
1. Navigate to the plugin configuration page.
2. Click **Buy / Renew Subscription** to acquire your license from the vendor portal.
3. Once purchased, paste your unique token into the **License Key** field and click **Validate License**. The status will turn green ("Active").

**Step 3: Configure AI Capabilities**
1. Obtain your Gemini API Key from Google AI Studio and paste it into the **Gemini API Key** field.
2. Set up your **System Instructions (Prompt)**. Example: *"You are an expert sales assistant for {StoreName}. Be polite, use emojis, and recommend up to 3 products when asked."*
3. Provide any custom store logic in the **Custom Knowledge Base** box (e.g. *"Free shipping is available for orders over $100."*).
4. Save the configuration. 

**Step 4: Engage Customers!**
The chat widget will immediately become visible to your customers in the bottom left corner of your public store!

---

### 🛠 Support & Updates
For detailed technical support, bug reports, or feature requests, please contact the developer via the support email provided upon purchase. License verification is strictly tied to the activated domain—please ensure you test on your production URL. 

# AI Feature Ideas for FlowBoard

Ideas for integrating AI into the application. Goal — learning how to integrate AI into a web application.

---

## Easy

### 1. Task description generation
The user enters a short title ("Fix login bug") and clicks a button — the AI writes a full description: what needs to be done and the Definition of Done.

### 2. Priority suggestion
After entering a title/description, the AI suggests a priority (Low / Medium / High / Critical) and explains why. The user can accept or change it.

### 3. Title improvement
The user writes something vague ("do the thing with the button"), the AI reformulates it into a clear, actionable title ("Add save button to task edit modal").

---

## Medium

### 4. Breaking a large task into subtasks
The user describes a large feature — the AI returns a list of 3–7 smaller tasks that are immediately created as cards in the "To Do" column.

> **Note:** Items 4 and 6 can logically be combined. If the chat (item 6) is implemented, task breakdown becomes just one of the chat commands: the user types "analyze this task and break it into subtasks" — and the AI creates the cards through the same interface.

### 5. Daily standup / board summary
A "Summarize Board" button — the AI looks at all columns and generates a text: what is done, what is in progress, what is blocked.

### 6. Task creation and board management via chat ⭐
A simple chat interface where the user types in natural language:
- "Create a task: update dependencies, high priority"
- "Analyze large task X and break it into subtasks"
- "Show a board summary"

The AI parses the intent and calls the appropriate API methods. Combines the functionality of items 4 and 5.

---

## Hard

### 7. Overload analysis
The AI checks how many Critical/High tasks are in "In Progress" and warns: "You have 5 critical tasks running simultaneously — I recommend revisiting priorities."

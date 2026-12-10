using Microsoft.Data.Sqlite;
using Sih1465Portal.Models;

namespace Sih1465Portal.Services;

public class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true
        }.ToString();
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public void Initialize()
    {
        using var conn = OpenConnection();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS users (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    full_name TEXT NOT NULL,
                    email TEXT UNIQUE NOT NULL,
                    password_hash TEXT NOT NULL,
                    role TEXT NOT NULL CHECK(role IN ('admin', 'institute')),
                    institute_name TEXT,
                    institute_code TEXT,
                    city TEXT,
                    state TEXT,
                    affiliated_university TEXT,
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
                );

                CREATE TABLE IF NOT EXISTS courses (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    code TEXT UNIQUE NOT NULL,
                    name TEXT NOT NULL,
                    level TEXT NOT NULL,
                    duration_years INTEGER NOT NULL,
                    total_semesters INTEGER NOT NULL,
                    recommended_credits INTEGER NOT NULL,
                    description TEXT,
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
                );

                CREATE TABLE IF NOT EXISTS branches (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    course_id INTEGER NOT NULL,
                    code TEXT NOT NULL,
                    name TEXT NOT NULL,
                    description TEXT,
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                    FOREIGN KEY (course_id) REFERENCES courses(id) ON DELETE CASCADE,
                    UNIQUE (course_id, code)
                );

                CREATE TABLE IF NOT EXISTS model_curricula (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    course_id INTEGER NOT NULL,
                    branch_id INTEGER NOT NULL,
                    title TEXT NOT NULL,
                    academic_year TEXT NOT NULL,
                    version TEXT NOT NULL DEFAULT '1.0',
                    status TEXT NOT NULL DEFAULT 'Published' CHECK(status IN ('Draft', 'Published')),
                    overview TEXT,
                    created_by INTEGER,
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                    FOREIGN KEY (course_id) REFERENCES courses(id) ON DELETE CASCADE,
                    FOREIGN KEY (branch_id) REFERENCES branches(id) ON DELETE CASCADE,
                    FOREIGN KEY (created_by) REFERENCES users(id) ON DELETE SET NULL
                );

                CREATE TABLE IF NOT EXISTS model_subjects (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    curriculum_id INTEGER NOT NULL,
                    semester INTEGER NOT NULL,
                    subject_code TEXT NOT NULL,
                    subject_name TEXT NOT NULL,
                    category TEXT NOT NULL,
                    lecture_hours INTEGER NOT NULL DEFAULT 3,
                    tutorial_hours INTEGER NOT NULL DEFAULT 0,
                    practical_hours INTEGER NOT NULL DEFAULT 0,
                    credits REAL NOT NULL,
                    syllabus TEXT NOT NULL,
                    course_outcomes TEXT NOT NULL,
                    is_elective INTEGER NOT NULL DEFAULT 0,
                    FOREIGN KEY (curriculum_id) REFERENCES model_curricula(id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS institute_curricula (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    institute_user_id INTEGER NOT NULL,
                    base_curriculum_id INTEGER,
                    course_id INTEGER NOT NULL,
                    branch_id INTEGER NOT NULL,
                    custom_title TEXT NOT NULL,
                    academic_year TEXT NOT NULL,
                    customization_notes TEXT,
                    status TEXT NOT NULL DEFAULT 'Draft' CHECK(status IN ('Draft', 'Active')),
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                    FOREIGN KEY (institute_user_id) REFERENCES users(id) ON DELETE CASCADE,
                    FOREIGN KEY (base_curriculum_id) REFERENCES model_curricula(id) ON DELETE SET NULL,
                    FOREIGN KEY (course_id) REFERENCES courses(id) ON DELETE CASCADE,
                    FOREIGN KEY (branch_id) REFERENCES branches(id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS institute_subjects (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    institute_curriculum_id INTEGER NOT NULL,
                    base_subject_id INTEGER,
                    semester INTEGER NOT NULL,
                    subject_code TEXT NOT NULL,
                    subject_name TEXT NOT NULL,
                    category TEXT NOT NULL,
                    lecture_hours INTEGER NOT NULL DEFAULT 3,
                    tutorial_hours INTEGER NOT NULL DEFAULT 0,
                    practical_hours INTEGER NOT NULL DEFAULT 0,
                    credits REAL NOT NULL,
                    syllabus TEXT NOT NULL,
                    course_outcomes TEXT NOT NULL,
                    is_elective INTEGER NOT NULL DEFAULT 0,
                    is_customized INTEGER NOT NULL DEFAULT 0,
                    FOREIGN KEY (institute_curriculum_id) REFERENCES institute_curricula(id) ON DELETE CASCADE,
                    FOREIGN KEY (base_subject_id) REFERENCES model_subjects(id) ON DELETE SET NULL
                );
                """;
            cmd.ExecuteNonQuery();
        }

        using var countCmd = conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM users";
        var count = Convert.ToInt32(countCmd.ExecuteScalar());
        if (count == 0)
        {
            SeedDemoData(conn);
        }
        else
        {
            UpgradeDemoHashesIfNeeded(conn);
        }
    }

    private static void UpgradeDemoHashesIfNeeded(SqliteConnection conn)
    {
        var demoAccounts = new Dictionary<string, string>
        {
            ["admin@sih1465-demo.edu.in"] = "Admin@123",
            ["institute@sih1465-demo.edu.in"] = "Institute@123",
            ["ceg@sih1465-demo.edu.in"] = "Institute@123"
        };

        foreach (var (email, plain) in demoAccounts)
        {
            using var check = conn.CreateCommand();
            check.CommandText = "SELECT id, password_hash FROM users WHERE LOWER(email) = @email";
            check.Parameters.AddWithValue("@email", email);
            using var reader = check.ExecuteReader();
            if (reader.Read())
            {
                var id = reader.GetInt32(0);
                var hash = reader.GetString(1);
                reader.Close();
                if (!hash.StartsWith("pbkdf2_sha256$", StringComparison.Ordinal))
                {
                    using var upd = conn.CreateCommand();
                    upd.CommandText = "UPDATE users SET password_hash = @hash WHERE id = @id";
                    upd.Parameters.AddWithValue("@hash", PasswordHelper.HashPassword(plain));
                    upd.Parameters.AddWithValue("@id", id);
                    upd.ExecuteNonQuery();
                }
            }
        }
    }

    private static void SeedDemoData(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();

        int InsertUser(string fullName, string email, string password, string role, string instName, string instCode, string city, string state, string uni)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO users (full_name, email, password_hash, role, institute_name, institute_code, city, state, affiliated_university)
                VALUES (@fn, @em, @ph, @rl, @in, @ic, @ct, @st, @un);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@fn", fullName);
            cmd.Parameters.AddWithValue("@em", email);
            cmd.Parameters.AddWithValue("@ph", PasswordHelper.HashPassword(password));
            cmd.Parameters.AddWithValue("@rl", role);
            cmd.Parameters.AddWithValue("@in", instName);
            cmd.Parameters.AddWithValue("@ic", instCode);
            cmd.Parameters.AddWithValue("@ct", city);
            cmd.Parameters.AddWithValue("@st", state);
            cmd.Parameters.AddWithValue("@un", uni);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        var adminId = InsertUser("Dr. Rajesh Verma (Demo Admin)", "admin@sih1465-demo.edu.in", "Admin@123", "admin",
            "SIH1465 Central Curriculum Cell (Demo)", "DEMO-ADMIN-01", "New Delhi", "Delhi", "Prototype Governance Portal");
        var inst1Id = InsertUser("Prof. Ananya Sharma", "institute@sih1465-demo.edu.in", "Institute@123", "institute",
            "Techno India Model Institute of Engineering (Demo)", "DEMO-INST-101", "Bhopal", "Madhya Pradesh", "RGPV Demo University");
        InsertUser("Dr. Vikram Nair", "ceg@sih1465-demo.edu.in", "Institute@123", "institute",
            "Western Valley College of Engineering (Demo)", "DEMO-INST-204", "Pune", "Maharashtra", "Savitribai Phule Demo University");

        int InsertCourse(string code, string name, string level, int yrs, int sems, int credits, string desc)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO courses (code, name, level, duration_years, total_semesters, recommended_credits, description)
                VALUES (@c, @n, @l, @y, @s, @cr, @d);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@c", code);
            cmd.Parameters.AddWithValue("@n", name);
            cmd.Parameters.AddWithValue("@l", level);
            cmd.Parameters.AddWithValue("@y", yrs);
            cmd.Parameters.AddWithValue("@s", sems);
            cmd.Parameters.AddWithValue("@cr", credits);
            cmd.Parameters.AddWithValue("@d", desc);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        var btechId = InsertCourse("BTECH", "B.Tech (Bachelor of Technology)", "Undergraduate", 4, 8, 160,
            "Four-year undergraduate engineering degree program structured across 8 semesters with core, elective, lab, and capstone project components.");
        var mtechId = InsertCourse("MTECH", "M.Tech (Master of Technology)", "Postgraduate", 2, 4, 68,
            "Two-year postgraduate engineering specialization focused on advanced theory, research methodology, and thesis dissertation.");
        var mcaId = InsertCourse("MCA", "MCA (Master of Computer Applications)", "Postgraduate", 2, 4, 80,
            "Two-year postgraduate computing degree emphasizing software systems, cloud architecture, and enterprise application development.");
        var dipId = InsertCourse("DIPLOMA", "Diploma in Engineering", "Diploma", 3, 6, 120,
            "Three-year practice-oriented engineering diploma emphasizing hands-on laboratory skills, workshop training, and industrial readiness.");

        int InsertBranch(int courseId, string code, string name, string desc)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO branches (course_id, code, name, description)
                VALUES (@cid, @c, @n, @d);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@cid", courseId);
            cmd.Parameters.AddWithValue("@c", code);
            cmd.Parameters.AddWithValue("@n", name);
            cmd.Parameters.AddWithValue("@d", desc);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        var cseId = InsertBranch(btechId, "CSE", "Computer Science and Engineering",
            "Covers algorithms, systems programming, databases, networks, artificial intelligence, and modern software engineering.");
        var eceId = InsertBranch(btechId, "ECE", "Electronics and Communication Engineering",
            "Covers analog and digital circuits, signal processing, VLSI, embedded systems, and wireless communication.");
        var eeeId = InsertBranch(btechId, "EEE", "Electrical and Electronics Engineering",
            "Covers electrical machines, power systems, control engineering, power electronics, and renewable energy grids.");
        var meId = InsertBranch(btechId, "ME", "Mechanical Engineering",
            "Covers engineering mechanics, thermodynamics, fluid dynamics, manufacturing, CAD/CAM, and robotics.");
        var ceId = InsertBranch(btechId, "CE", "Civil Engineering",
            "Covers structural engineering, geotechnical analysis, surveying, transportation systems, and environmental engineering.");
        var mtechAiId = InsertBranch(mtechId, "CSE-AI", "Computer Science & Engineering (AI & ML)",
            "Postgraduate specialization in deep learning, NLP, reinforcement learning, and scalable AI systems.");
        InsertBranch(mtechId, "VLSI", "VLSI Design & Embedded Systems",
            "Postgraduate specialization in CMOS architecture, hardware verification, and real-time SoC design.");
        InsertBranch(mcaId, "CA", "Computer Applications",
            "Applied computing curriculum spanning full-stack web engineering, cloud native apps, and data analytics.");
        InsertBranch(dipId, "DCSE", "Diploma in Computer Engineering",
            "Skill-focused diploma covering programming basics, networking, hardware maintenance, and web development.");

        int InsertCurriculum(int courseId, int branchId, string title, string year, string ver, string overview)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO model_curricula (course_id, branch_id, title, academic_year, version, status, overview, created_by)
                VALUES (@cid, @bid, @t, @y, @v, 'Published', @ov, @cb);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@cid", courseId);
            cmd.Parameters.AddWithValue("@bid", branchId);
            cmd.Parameters.AddWithValue("@t", title);
            cmd.Parameters.AddWithValue("@y", year);
            cmd.Parameters.AddWithValue("@v", ver);
            cmd.Parameters.AddWithValue("@ov", overview);
            cmd.Parameters.AddWithValue("@cb", adminId);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        var currCse = InsertCurriculum(btechId, cseId, "Sample Model Curriculum: B.Tech in Computer Science & Engineering", "2025-26", "2.0 (Demo)",
            "Demonstration 8-semester undergraduate model curriculum balancing Basic Sciences, Core Computing, Emerging Tech Electives, and Project Work.");
        var currEce = InsertCurriculum(btechId, eceId, "Sample Model Curriculum: B.Tech in Electronics & Communication Engineering", "2025-26", "1.2 (Demo)",
            "Demonstration curriculum emphasizing semiconductor devices, signal processing, communication networks, and VLSI/Embedded labs.");
        var currEee = InsertCurriculum(btechId, eeeId, "Sample Model Curriculum: B.Tech in Electrical & Electronics Engineering", "2025-26", "1.0 (Demo)",
            "Demonstration curriculum covering circuit theory, electrical machines, smart power grids, control systems, and power electronics.");
        var currMe = InsertCurriculum(btechId, meId, "Sample Model Curriculum: B.Tech in Mechanical Engineering", "2025-26", "1.1 (Demo)",
            "Demonstration curriculum combining classical thermo-fluids and design with modern CAD/CAM, automation, and additive manufacturing.");
        var currCe = InsertCurriculum(btechId, ceId, "Sample Model Curriculum: B.Tech in Civil Engineering", "2025-26", "1.0 (Demo)",
            "Demonstration curriculum covering sustainable infrastructure, structural design, geotechnics, hydrology, and BIM-enabled construction.");
        var currAi = InsertCurriculum(mtechId, mtechAiId, "Sample Model Curriculum: M.Tech in CSE (AI & Machine Learning)", "2025-26", "1.0 (Demo)",
            "Demonstration postgraduate curriculum focused on advanced statistical learning, deep neural networks, NLP, and research dissertation.");

        void InsertSubj(int currId, int sem, string code, string name, string cat, int l, int t, int p, double cr, int elec, string syl, string cos)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO model_subjects
                (curriculum_id, semester, subject_code, subject_name, category, lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective)
                VALUES (@cid, @sem, @code, @name, @cat, @l, @t, @p, @cr, @syl, @cos, @el);
                """;
            cmd.Parameters.AddWithValue("@cid", currId);
            cmd.Parameters.AddWithValue("@sem", sem);
            cmd.Parameters.AddWithValue("@code", code);
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@cat", cat);
            cmd.Parameters.AddWithValue("@l", l);
            cmd.Parameters.AddWithValue("@t", t);
            cmd.Parameters.AddWithValue("@p", p);
            cmd.Parameters.AddWithValue("@cr", cr);
            cmd.Parameters.AddWithValue("@syl", syl);
            cmd.Parameters.AddWithValue("@cos", cos);
            cmd.Parameters.AddWithValue("@el", elec);
            cmd.ExecuteNonQuery();
        }

        // B.Tech CSE (Semesters 1-8)
        InsertSubj(currCse, 1, "BSC-101", "Engineering Mathematics I (Calculus & Linear Algebra)", "BSC", 3, 1, 0, 4.0, 0,
            "Unit 1: Differential & Integral Calculus, Rolle's and Mean Value Theorems.\nUnit 2: Matrices, Rank, Eigenvalues, Eigenvectors, Cayley-Hamilton Theorem.\nUnit 3: Vector Spaces, Linear Independence, Inner Product Spaces.\nUnit 4: Multivariable Calculus, Partial Derivatives, Multiple Integrals.",
            "CO1: Apply matrix algebra to solve linear engineering systems.\nCO2: Analyze eigenvalues and diagonalization for engineering transformations.\nCO3: Evaluate multivariable derivatives and integrals for physical modeling.");
        InsertSubj(currCse, 1, "ESC-102", "Programming for Problem Solving", "ESC", 3, 0, 2, 4.0, 0,
            "Unit 1: Algorithms, Flowcharts, C/C# Fundamentals, Data Types and Control Flow.\nUnit 2: Functions, Recursion, Arrays, Strings, and Pointers.\nUnit 3: Structures, File Handling, and Modular Programming.\nUnit 4: Searching, Sorting Basics, and Lab Implementation.",
            "CO1: Formulate structured algorithms for computational problems.\nCO2: Implement modular programs using functions, arrays, and recursion.\nCO3: Develop file-based applications with clean debugging practices.");
        InsertSubj(currCse, 1, "BSC-103", "Engineering Physics & Semiconductors", "BSC", 3, 1, 2, 5.0, 0,
            "Unit 1: Wave Optics, Interference, Diffraction, and Lasers.\nUnit 2: Quantum Mechanics Foundations and Schrodinger Equation.\nUnit 3: Semiconductor Physics, Fermi Levels, PN Junctions.",
            "CO1: Explain wave and quantum phenomena underlying modern computing hardware.\nCO2: Analyze carrier transport in intrinsic and extrinsic semiconductors.");
        InsertSubj(currCse, 2, "BSC-201", "Engineering Mathematics II (Probability & Differential Equations)", "BSC", 3, 1, 0, 4.0, 0,
            "Unit 1: Ordinary Differential Equations and Laplace Transforms.\nUnit 2: Probability Spaces, Random Variables, Bayes Theorem.\nUnit 3: Binomial, Poisson, Normal Distributions and Hypothesis Testing.",
            "CO1: Solve higher-order differential equations using Laplace transforms.\nCO2: Model uncertainty using discrete and continuous probability distributions.");
        InsertSubj(currCse, 2, "ESC-202", "Digital Logic & Computer Fundamentals", "ESC", 3, 0, 2, 4.0, 0,
            "Unit 1: Number Systems, Boolean Algebra, Karnaugh Maps.\nUnit 2: Combinational Circuits (Adders, Multiplexers, Decoders).\nUnit 3: Sequential Circuits (Flip-Flops, Counters, Shift Registers).",
            "CO1: Simplify Boolean expressions using K-maps and logic identities.\nCO2: Design combinational and sequential digital hardware circuits.");
        InsertSubj(currCse, 2, "HSMC-203", "Technical Communication & Professional Ethics", "HSMC", 2, 0, 2, 3.0, 0,
            "Unit 1: Technical Report Writing, Proposals, and Documentation.\nUnit 2: Oral Presentations and Engineering Ethics.",
            "CO1: Produce clear technical reports and software documentation.\nCO2: Evaluate ethical responsibilities in engineering practice.");
        InsertSubj(currCse, 3, "PCC-CS301", "Data Structures and Algorithms", "PCC", 3, 1, 2, 5.0, 0,
            "Unit 1: Asymptotic Complexity, Arrays, Linked Lists, Stacks, and Queues.\nUnit 2: Trees, Binary Search Trees, AVL Trees, Heaps, and Priority Queues.\nUnit 3: Graphs, BFS, DFS, Shortest Paths, Minimum Spanning Trees.\nUnit 4: Hashing, Sorting Algorithms, and Lab Implementation.",
            "CO1: Analyze time and space complexity of iterative and recursive algorithms.\nCO2: Select optimal linear and hierarchical data structures for problem solving.\nCO3: Implement graph and sorting algorithms efficiently in code.");
        InsertSubj(currCse, 3, "PCC-CS302", "Discrete Mathematics & Graph Theory", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: Propositional & Predicate Logic, Proof Techniques.\nUnit 2: Sets, Relations, Functions, Partial Orders, and Lattices.\nUnit 3: Graph Theory, Planar Graphs, Coloring, and Trees.",
            "CO1: Construct rigorous mathematical proofs using induction and logic.\nCO2: Solve connectivity and optimization problems using graph theory.");
        InsertSubj(currCse, 3, "PCC-CS303", "Computer Organization & Architecture", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: Instruction Set Architecture, Addressing Modes, RISC vs CISC.\nUnit 2: ALU Design, Control Unit, Instruction Pipelining.\nUnit 3: Cache Memory, Virtual Memory, and I/O Subsystems.",
            "CO1: Explain instruction execution cycles and datapath design.\nCO2: Analyze cache hierarchy and virtual memory address translation.");
        InsertSubj(currCse, 4, "PCC-CS401", "Operating Systems", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: OS Architecture, Processes, Threads, and CPU Scheduling.\nUnit 2: Process Synchronization, Semaphores, Deadlocks.\nUnit 3: Memory Management, Paging, File Systems.",
            "CO1: Compare CPU scheduling and multithreading strategies.\nCO2: Solve concurrency and deadlock problems using synchronization primitives.");
        InsertSubj(currCse, 4, "PCC-CS402", "Database Management Systems", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: ER Modeling, Relational Model, SQL.\nUnit 2: Functional Dependencies, Normalization (1NF to BCNF).\nUnit 3: Indexing (B+ Trees), Transactions, ACID, Concurrency Control.",
            "CO1: Design normalized relational database schemas from ER specifications.\nCO2: Write complex analytical SQL queries, views, and triggers.");
        InsertSubj(currCse, 4, "PCC-CS403", "Design & Analysis of Algorithms", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: Recurrences, Divide and Conquer, Master Theorem.\nUnit 2: Greedy Algorithms and Dynamic Programming.\nUnit 3: P, NP, NP-Completeness, and Approximation Algorithms.",
            "CO1: Design efficient algorithms using divide-and-conquer, greedy, and DP.\nCO2: Classify intractable problems via polynomial-time reductions.");
        InsertSubj(currCse, 5, "PCC-CS501", "Computer Networks", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: OSI & TCP/IP Models, Data Link & MAC Layers.\nUnit 2: IPv4/IPv6 Routing, TCP Congestion Control, HTTP/DNS/TLS.",
            "CO1: Explain layered network protocols and packet encapsulation.\nCO2: Build client-server networked applications using socket APIs.");
        InsertSubj(currCse, 5, "PCC-CS502", "Software Engineering & Agile Practices", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: SDLC Models, Agile Scrum, Requirements Engineering.\nUnit 2: Design Patterns, Automated Testing, CI/CD & DevOps.",
            "CO1: Elicit and document testable software requirements.\nCO2: Execute automated test suites and collaborative Git workflows.");
        InsertSubj(currCse, 5, "PEC-CS503", "Artificial Intelligence & Machine Learning", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: Search Algorithms, Knowledge Representation.\nUnit 2: Supervised & Unsupervised Learning, Neural Networks.",
            "CO1: Implement heuristic search and reasoning agents.\nCO2: Train and validate supervised and unsupervised ML pipelines.");
        InsertSubj(currCse, 6, "PCC-CS601", "Compiler Design", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: Lexical Analysis, Finite Automata.\nUnit 2: Syntax Analysis (LL/LR), Intermediate Code & Optimization.",
            "CO1: Construct lexical analyzers and top-down/bottom-up parsers.\nCO2: Apply local and global compiler optimization techniques.");
        InsertSubj(currCse, 6, "PEC-CS602", "Cloud Computing & Distributed Systems", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: Virtualization, Docker Containers, Microservices.\nUnit 2: Distributed Consensus, Kubernetes, Cloud Security.",
            "CO1: Containerize and deploy scalable web applications.\nCO2: Design fault-tolerant distributed workflows.");
        InsertSubj(currCse, 6, "OEC-CS603", "Open Elective: Data Visualization & Analytics", "OEC", 3, 0, 0, 3.0, 1,
            "Unit 1: Exploratory Data Analysis and Data Cleaning.\nUnit 2: Visual Encoding Principles and Interactive Dashboards.",
            "CO1: Clean and summarize multi-dimensional real-world datasets.\nCO2: Create interactive visual dashboards for decision support.");
        InsertSubj(currCse, 7, "PEC-CS701", "Information & Cyber Security", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: Symmetric & Asymmetric Cryptography (AES, RSA, ECC).\nUnit 2: PKI, OAuth/JWT, OWASP Top 10 & Secure Coding Lab.",
            "CO1: Apply cryptographic primitives for confidentiality and integrity.\nCO2: Identify and remediate common web and network vulnerabilities.");
        InsertSubj(currCse, 7, "PROJ-CS702", "Major Project Phase I & Seminar", "PROJ", 0, 0, 8, 4.0, 0,
            "Problem Identification, Literature Survey, System Architecture Design, and Prototype Milestone.",
            "CO1: Formulate a real-world engineering problem through literature review.\nCO2: Architect a working software/hardware prototype.");
        InsertSubj(currCse, 8, "PROJ-CS801", "Major Project Phase II / Industry Internship", "PROJ", 0, 0, 16, 8.0, 0,
            "Full Implementation, Testing, Benchmarking, Deployment, Final Project Thesis, and Viva-Voce.",
            "CO1: Deliver a complete, tested engineering solution.\nCO2: Author a comprehensive technical dissertation.");
        InsertSubj(currCse, 8, "OEC-CS802", "Open Elective: Entrepreneurship & IPR", "OEC", 3, 0, 0, 3.0, 1,
            "Unit 1: Lean Startup Canvas, Market Validation.\nUnit 2: Patents, Copyrights, Trademarks, Venture Finance.",
            "CO1: Develop a viable technology startup business model.\nCO2: Navigate patent filing and IP protection frameworks.");

        // ECE
        InsertSubj(currEce, 1, "BSC-EC101", "Engineering Mathematics & Complex Analysis", "BSC", 3, 1, 0, 4.0, 0,
            "Unit 1: Calculus & Matrices.\nUnit 2: Vector Calculus & Complex Variables.",
            "CO1: Solve engineering problems using vector and complex calculus.");
        InsertSubj(currEce, 2, "ESC-EC201", "Basic Electronic Devices & Circuits", "ESC", 3, 0, 2, 4.0, 0,
            "Unit 1: PN Junction Diodes, BJT & MOSFET Biasing.\nUnit 2: Operational Amplifiers Lab.",
            "CO1: Analyze diode, BJT, and MOSFET circuit behavior.");
        InsertSubj(currEce, 3, "PCC-EC301", "Signals and Systems", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: LTI Systems, Fourier Series & Transform.\nUnit 2: Laplace & Z-Transform Analysis.",
            "CO1: Classify signals and determine LTI system responses.");
        InsertSubj(currEce, 4, "PCC-EC401", "Analog & Digital Communication Systems", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: AM/FM/PM Modulation.\nUnit 2: Sampling, PCM, ASK/FSK/PSK/QAM.",
            "CO1: Evaluate SNR and bit-error performance in noisy channels.");
        InsertSubj(currEce, 5, "PCC-EC501", "Microprocessors & Embedded Systems", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: ARM Cortex Architecture & Embedded C.\nUnit 2: UART/SPI/I2C & RTOS Fundamentals.",
            "CO1: Design real-time embedded applications using RTOS tasks.");
        InsertSubj(currEce, 6, "PEC-EC601", "VLSI Design & CMOS Technology", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: CMOS Inverter Characteristics.\nUnit 2: Verilog HDL Synthesis & Timing Analysis.",
            "CO1: Implement and simulate digital subsystems in Verilog HDL.");

        // EEE
        InsertSubj(currEee, 1, "ESC-EE101", "Basic Electrical Engineering", "ESC", 3, 0, 2, 4.0, 0,
            "Unit 1: DC & AC Circuit Theorems.\nUnit 2: Transformers and Electrical Safety Lab.",
            "CO1: Solve DC and AC networks using circuit laws.");
        InsertSubj(currEee, 3, "PCC-EE301", "Electrical Machines I", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: DC Generators & Motors.\nUnit 2: Single & Three-Phase Transformers.",
            "CO1: Evaluate torque-speed characteristics of DC machines.");
        InsertSubj(currEee, 4, "PCC-EE401", "Power Systems & Protection", "PCC", 3, 1, 2, 5.0, 0,
            "Unit 1: Transmission Line Modeling and Load Flow.\nUnit 2: Fault Analysis and Protective Relays.",
            "CO1: Design protection schemes for power grids.");
        InsertSubj(currEee, 5, "PCC-EE501", "Control Systems Engineering", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: Transfer Functions, Bode & Nyquist Plots.\nUnit 2: PID Controllers & State-Space Modeling.",
            "CO1: Tune PID controllers for dynamic specifications.");
        InsertSubj(currEee, 6, "PEC-EE601", "Power Electronics & Smart Grids", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: Inverters & DC-DC Converters.\nUnit 2: Renewable Integration and Microgrid Control.",
            "CO1: Design converter topologies for solar and motor drives.");

        // ME
        InsertSubj(currMe, 1, "ESC-ME101", "Engineering Graphics & CAD", "ESC", 1, 0, 4, 3.0, 0,
            "Unit 1: Orthographic & Isometric Projections.\nUnit 2: 3D Solid Modeling in CAD.",
            "CO1: Create parametric 3D assemblies in CAD.");
        InsertSubj(currMe, 3, "PCC-ME301", "Engineering Thermodynamics", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: Laws of Thermodynamics & Entropy.\nUnit 2: Power & Refrigeration Cycles.",
            "CO1: Evaluate thermal efficiency of power cycles.");
        InsertSubj(currMe, 4, "PCC-ME401", "Strength of Materials & Fluid Mechanics", "PCC", 3, 1, 2, 5.0, 0,
            "Unit 1: Stress, Strain, Bending Moment.\nUnit 2: Bernoulli's Equation & Boundary Layers.",
            "CO1: Calculate stresses and deflections in beams and shafts.");
        InsertSubj(currMe, 6, "PEC-ME601", "CAD/CAM & Industrial Robotics", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: CNC Part Programming.\nUnit 2: Robot Kinematics & Industrial Automation.",
            "CO1: Model forward and inverse kinematics of robotic manipulators.");

        // CE
        InsertSubj(currCe, 1, "ESC-CE101", "Engineering Geology & Building Materials", "ESC", 3, 0, 2, 4.0, 0,
            "Unit 1: Mineralogy & Rock Mechanics.\nUnit 2: Cement, Aggregates & Sustainable Materials.",
            "CO1: Test mechanical properties of construction materials.");
        InsertSubj(currCe, 3, "PCC-CE301", "Structural Analysis", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: Determinate & Indeterminate Trusses.\nUnit 2: Moment Distribution & Matrix Stiffness.",
            "CO1: Analyze indeterminate frames using matrix stiffness.");
        InsertSubj(currCe, 4, "PCC-CE401", "Geotechnical Engineering", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: Soil Classification & Permeability.\nUnit 2: Shear Strength & Foundations.",
            "CO1: Design safe bearing capacity for foundations.");
        InsertSubj(currCe, 5, "PCC-CE501", "Concrete Technology & RCC Design", "PCC", 3, 1, 2, 5.0, 0,
            "Unit 1: Concrete Mix Design.\nUnit 2: Limit State Design of Beams & Slabs per IS 456.",
            "CO1: Detail reinforced concrete structural members.");

        // M.Tech AI
        InsertSubj(currAi, 1, "PCC-AI101", "Mathematical Foundations of Machine Learning", "PCC", 3, 1, 0, 4.0, 0,
            "Unit 1: Convex Optimization.\nUnit 2: Statistical Learning Theory & Graphical Models.",
            "CO1: Formulate ML training as convex/non-convex optimization.");
        InsertSubj(currAi, 1, "PCC-AI102", "Deep Learning Architectures", "PCC", 3, 0, 2, 4.0, 0,
            "Unit 1: CNNs, ResNets, Transformers.\nUnit 2: Generative Models (VAEs, Diffusion) Lab.",
            "CO1: Train deep vision and transformer models.");
        InsertSubj(currAi, 2, "PEC-AI201", "Natural Language Processing & LLMs", "PEC", 3, 0, 2, 4.0, 1,
            "Unit 1: Tokenization, Embeddings, Attention.\nUnit 2: Instruction Tuning, RAG & Evaluation.",
            "CO1: Build retrieval-augmented and fine-tuned NLP systems.");
        InsertSubj(currAi, 3, "PROJ-AI301", "M.Tech Dissertation Phase I", "PROJ", 0, 0, 24, 12.0, 0,
            "Research Problem Formulation, Literature Review & Mid-Term Defense.",
            "CO1: Conduct independent reproducible AI research.");
        InsertSubj(currAi, 4, "PROJ-AI401", "M.Tech Dissertation Phase II", "PROJ", 0, 0, 32, 16.0, 0,
            "Experimental Validation, Publication Draft & Final Thesis.",
            "CO1: Defend original research contributions.");

        // Sample Institute Customized Curriculum for Demo Institute 1
        int instCurrId;
        using (var icCmd = conn.CreateCommand())
        {
            icCmd.Transaction = tx;
            icCmd.CommandText = """
                INSERT INTO institute_curricula
                (institute_user_id, base_curriculum_id, course_id, branch_id, custom_title, academic_year, customization_notes, status)
                VALUES (@uid, @bcid, @cid, @bid, @title, '2025-26', @notes, 'Active');
                SELECT last_insert_rowid();
                """;
            icCmd.Parameters.AddWithValue("@uid", inst1Id);
            icCmd.Parameters.AddWithValue("@bcid", currCse);
            icCmd.Parameters.AddWithValue("@cid", btechId);
            icCmd.Parameters.AddWithValue("@bid", cseId);
            icCmd.Parameters.AddWithValue("@title", "B.Tech CSE — Industry & AI Specialization Track (Demo Customization)");
            icCmd.Parameters.AddWithValue("@notes", "Adopted from the base B.Tech CSE Model Curriculum with regional industry electives in Generative AI & Cloud Native Engineering.");
            instCurrId = Convert.ToInt32(icCmd.ExecuteScalar());
        }

        var baseList = new List<SubjectItem>();
        using (var readBase = conn.CreateCommand())
        {
            readBase.Transaction = tx;
            readBase.CommandText = "SELECT * FROM model_subjects WHERE curriculum_id = @cid ORDER BY semester, id";
            readBase.Parameters.AddWithValue("@cid", currCse);
            using var r = readBase.ExecuteReader();
            while (r.Read())
            {
                baseList.Add(ReadSubject(r, isInst: false));
            }
        }

        foreach (var row in baseList)
        {
            var isCustom = 0;
            var sName = row.SubjectName;
            var syl = row.Syllabus;
            var cos = row.CourseOutcomes;
            if (row.SubjectCode == "PEC-CS602")
            {
                sName = "Cloud Native & Generative AI Systems (Customized)";
                syl = "Unit 1: Containers, Kubernetes Orchestration, Microservices.\nUnit 2: Distributed Inference & LLM Serving Architectures.\nUnit 3: Vector Databases, Retrieval-Augmented Pipelines, MLOps.";
                cos = "CO1: Deploy containerized microservices and AI inference APIs.\nCO2: Design observable, fault-tolerant cloud-native pipelines.";
                isCustom = 1;
            }

            using var ins = conn.CreateCommand();
            ins.Transaction = tx;
            ins.CommandText = """
                INSERT INTO institute_subjects
                (institute_curriculum_id, base_subject_id, semester, subject_code, subject_name, category,
                 lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective, is_customized)
                VALUES (@icid, @bsid, @sem, @code, @name, @cat, @l, @t, @p, @cr, @syl, @cos, @el, @cust);
                """;
            ins.Parameters.AddWithValue("@icid", instCurrId);
            ins.Parameters.AddWithValue("@bsid", row.Id);
            ins.Parameters.AddWithValue("@sem", row.Semester);
            ins.Parameters.AddWithValue("@code", row.SubjectCode);
            ins.Parameters.AddWithValue("@name", sName);
            ins.Parameters.AddWithValue("@cat", row.Category);
            ins.Parameters.AddWithValue("@l", row.LectureHours);
            ins.Parameters.AddWithValue("@t", row.TutorialHours);
            ins.Parameters.AddWithValue("@p", row.PracticalHours);
            ins.Parameters.AddWithValue("@cr", row.Credits);
            ins.Parameters.AddWithValue("@syl", syl);
            ins.Parameters.AddWithValue("@cos", cos);
            ins.Parameters.AddWithValue("@el", row.IsElective ? 1 : 0);
            ins.Parameters.AddWithValue("@cust", isCustom);
            ins.ExecuteNonQuery();
        }

        tx.Commit();
    }

    // ------------------------------------------------------------------
    // Authentication & Users
    // ------------------------------------------------------------------
    public PortalUser? GetUserByEmail(string email)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM users WHERE LOWER(email) = LOWER(@email)";
        cmd.Parameters.AddWithValue("@email", email.Trim());
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    public PortalUser? GetUserById(int id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM users WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    public int CreateUser(string fullName, string email, string password, string role, string? instituteName, string? instituteCode, string? city, string? state, string? affiliatedUni)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO users (full_name, email, password_hash, role, institute_name, institute_code, city, state, affiliated_university)
            VALUES (@fn, @em, @ph, @rl, @in, @ic, @ct, @st, @un);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@fn", fullName.Trim());
        cmd.Parameters.AddWithValue("@em", email.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("@ph", PasswordHelper.HashPassword(password));
        cmd.Parameters.AddWithValue("@rl", role);
        cmd.Parameters.AddWithValue("@in", (object?)instituteName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ic", (object?)instituteCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ct", (object?)city ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@st", (object?)state ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@un", (object?)affiliatedUni ?? DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<PortalUser> GetInstitutes(string? q = null, int? limit = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var sql = """
            SELECT u.*, COUNT(DISTINCT ic.id) AS adopted_count
            FROM users u
            LEFT JOIN institute_curricula ic ON ic.institute_user_id = u.id
            WHERE u.role = 'institute'
            """;
        if (!string.IsNullOrWhiteSpace(q))
        {
            sql += " AND (u.institute_name LIKE @q OR u.institute_code LIKE @q OR u.state LIKE @q OR u.city LIKE @q)";
            cmd.Parameters.AddWithValue("@q", $"%{q.Trim()}%");
        }
        sql += " GROUP BY u.id ORDER BY u.id DESC";
        if (limit.HasValue)
        {
            sql += $" LIMIT {limit.Value}";
        }
        cmd.CommandText = sql;

        var list = new List<PortalUser>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var u = ReadUser(r);
            u.AdoptedCount = r.GetInt32(r.GetOrdinal("adopted_count"));
            list.Add(u);
        }
        return list;
    }

    // ------------------------------------------------------------------
    // Stats
    // ------------------------------------------------------------------
    public PortalStats GetStats()
    {
        using var conn = OpenConnection();
        int Scalar(string sql)
        {
            using var c = conn.CreateCommand();
            c.CommandText = sql;
            return Convert.ToInt32(c.ExecuteScalar());
        }

        return new PortalStats
        {
            Courses = Scalar("SELECT COUNT(*) FROM courses"),
            Branches = Scalar("SELECT COUNT(*) FROM branches"),
            Curricula = Scalar("SELECT COUNT(*) FROM model_curricula"),
            PublishedCurricula = Scalar("SELECT COUNT(*) FROM model_curricula WHERE status = 'Published'"),
            Subjects = Scalar("SELECT COUNT(*) FROM model_subjects"),
            Institutes = Scalar("SELECT COUNT(*) FROM users WHERE role = 'institute'"),
            CustomCurricula = Scalar("SELECT COUNT(*) FROM institute_curricula")
        };
    }

    // ------------------------------------------------------------------
    // Courses
    // ------------------------------------------------------------------
    public List<Course> GetCourses(string? q = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var sql = """
            SELECT c.*, COUNT(DISTINCT b.id) AS branch_count, COUNT(DISTINCT mc.id) AS curriculum_count
            FROM courses c
            LEFT JOIN branches b ON b.course_id = c.id
            LEFT JOIN model_curricula mc ON mc.course_id = c.id
            """;
        if (!string.IsNullOrWhiteSpace(q))
        {
            sql += " WHERE c.code LIKE @q OR c.name LIKE @q OR c.level LIKE @q";
            cmd.Parameters.AddWithValue("@q", $"%{q.Trim()}%");
        }
        sql += " GROUP BY c.id ORDER BY c.id ASC";
        cmd.CommandText = sql;

        var list = new List<Course>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Course
            {
                Id = r.GetInt32(r.GetOrdinal("id")),
                Code = r.GetString(r.GetOrdinal("code")),
                Name = r.GetString(r.GetOrdinal("name")),
                Level = r.GetString(r.GetOrdinal("level")),
                DurationYears = r.GetInt32(r.GetOrdinal("duration_years")),
                TotalSemesters = r.GetInt32(r.GetOrdinal("total_semesters")),
                RecommendedCredits = r.GetInt32(r.GetOrdinal("recommended_credits")),
                Description = r.IsDBNull(r.GetOrdinal("description")) ? null : r.GetString(r.GetOrdinal("description")),
                BranchCount = r.GetInt32(r.GetOrdinal("branch_count")),
                CurriculumCount = r.GetInt32(r.GetOrdinal("curriculum_count"))
            });
        }
        return list;
    }

    public bool CreateCourse(string code, string name, string level, int years, int sems, int credits, string? desc)
    {
        try
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO courses (code, name, level, duration_years, total_semesters, recommended_credits, description)
                VALUES (@c, @n, @l, @y, @s, @cr, @d)
                """;
            cmd.Parameters.AddWithValue("@c", code.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@n", name.Trim());
            cmd.Parameters.AddWithValue("@l", level.Trim());
            cmd.Parameters.AddWithValue("@y", years);
            cmd.Parameters.AddWithValue("@s", sems);
            cmd.Parameters.AddWithValue("@cr", credits);
            cmd.Parameters.AddWithValue("@d", (object?)desc?.Trim() ?? DBNull.Value);
            cmd.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public bool UpdateCourse(int id, string code, string name, string level, int years, int sems, int credits, string? desc)
    {
        try
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                UPDATE courses
                SET code = @c, name = @n, level = @l, duration_years = @y, total_semesters = @s,
                    recommended_credits = @cr, description = @d
                WHERE id = @id
                """;
            cmd.Parameters.AddWithValue("@c", code.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@n", name.Trim());
            cmd.Parameters.AddWithValue("@l", level.Trim());
            cmd.Parameters.AddWithValue("@y", years);
            cmd.Parameters.AddWithValue("@s", sems);
            cmd.Parameters.AddWithValue("@cr", credits);
            cmd.Parameters.AddWithValue("@d", (object?)desc?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public void DeleteCourse(int id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM courses WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    // ------------------------------------------------------------------
    // Branches
    // ------------------------------------------------------------------
    public List<Branch> GetBranches(int? courseId = null, string? q = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var sql = """
            SELECT b.*, c.code AS course_code, c.name AS course_name,
                   COUNT(DISTINCT mc.id) AS curriculum_count
            FROM branches b
            JOIN courses c ON b.course_id = c.id
            LEFT JOIN model_curricula mc ON mc.branch_id = b.id
            WHERE 1=1
            """;
        if (courseId.HasValue)
        {
            sql += " AND b.course_id = @cid";
            cmd.Parameters.AddWithValue("@cid", courseId.Value);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            sql += " AND (b.code LIKE @q OR b.name LIKE @q OR c.name LIKE @q)";
            cmd.Parameters.AddWithValue("@q", $"%{q.Trim()}%");
        }
        sql += " GROUP BY b.id ORDER BY c.code, b.name";
        cmd.CommandText = sql;

        var list = new List<Branch>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Branch
            {
                Id = r.GetInt32(r.GetOrdinal("id")),
                CourseId = r.GetInt32(r.GetOrdinal("course_id")),
                CourseCode = r.GetString(r.GetOrdinal("course_code")),
                CourseName = r.GetString(r.GetOrdinal("course_name")),
                Code = r.GetString(r.GetOrdinal("code")),
                Name = r.GetString(r.GetOrdinal("name")),
                Description = r.IsDBNull(r.GetOrdinal("description")) ? null : r.GetString(r.GetOrdinal("description")),
                CurriculumCount = r.GetInt32(r.GetOrdinal("curriculum_count"))
            });
        }
        return list;
    }

    public bool CreateBranch(int courseId, string code, string name, string? desc)
    {
        try
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO branches (course_id, code, name, description) VALUES (@cid, @c, @n, @d)";
            cmd.Parameters.AddWithValue("@cid", courseId);
            cmd.Parameters.AddWithValue("@c", code.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@n", name.Trim());
            cmd.Parameters.AddWithValue("@d", (object?)desc?.Trim() ?? DBNull.Value);
            cmd.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public bool UpdateBranch(int id, int courseId, string code, string name, string? desc)
    {
        try
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE branches SET course_id = @cid, code = @c, name = @n, description = @d WHERE id = @id";
            cmd.Parameters.AddWithValue("@cid", courseId);
            cmd.Parameters.AddWithValue("@c", code.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@n", name.Trim());
            cmd.Parameters.AddWithValue("@d", (object?)desc?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public void DeleteBranch(int id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM branches WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    // ------------------------------------------------------------------
    // Model Curricula & Subjects
    // ------------------------------------------------------------------
    public List<ModelCurriculum> GetModelCurricula(bool publishedOnly = true, int? courseId = null, int? branchId = null, string? academicYear = null, string? q = null, int? limit = null, bool descOrder = false)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var sql = """
            SELECT mc.*, c.code AS course_code, c.name AS course_name, c.total_semesters, c.recommended_credits,
                   b.code AS branch_code, b.name AS branch_name,
                   COUNT(DISTINCT ms.id) AS subject_count,
                   COALESCE(SUM(ms.credits), 0) AS total_credits
            FROM model_curricula mc
            JOIN courses c ON mc.course_id = c.id
            JOIN branches b ON mc.branch_id = b.id
            LEFT JOIN model_subjects ms ON ms.curriculum_id = mc.id
            WHERE 1=1
            """;
        if (publishedOnly)
            sql += " AND mc.status = 'Published'";
        if (courseId.HasValue)
        {
            sql += " AND mc.course_id = @cid";
            cmd.Parameters.AddWithValue("@cid", courseId.Value);
        }
        if (branchId.HasValue)
        {
            sql += " AND mc.branch_id = @bid";
            cmd.Parameters.AddWithValue("@bid", branchId.Value);
        }
        if (!string.IsNullOrWhiteSpace(academicYear))
        {
            sql += " AND mc.academic_year = @yr";
            cmd.Parameters.AddWithValue("@yr", academicYear.Trim());
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            sql += """
                 AND (
                    mc.title LIKE @q OR c.name LIKE @q OR c.code LIKE @q
                    OR b.name LIKE @q OR b.code LIKE @q
                    OR EXISTS (
                        SELECT 1 FROM model_subjects s2
                        WHERE s2.curriculum_id = mc.id
                          AND (s2.subject_name LIKE @q OR s2.subject_code LIKE @q)
                    )
                )
                """;
            cmd.Parameters.AddWithValue("@q", $"%{q.Trim()}%");
        }
        sql += descOrder ? " GROUP BY mc.id ORDER BY mc.id DESC" : " GROUP BY mc.id ORDER BY c.id, b.name";
        if (limit.HasValue)
            sql += $" LIMIT {limit.Value}";
        cmd.CommandText = sql;

        var list = new List<ModelCurriculum>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(ReadModelCurriculum(r));
        return list;
    }

    public List<string> GetPublishedAcademicYears()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT academic_year FROM model_curricula WHERE status = 'Published' ORDER BY academic_year DESC";
        var years = new List<string>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            years.Add(r.GetString(0));
        return years;
    }

    public ModelCurriculum? GetModelCurriculumById(int id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT mc.*, c.code AS course_code, c.name AS course_name, c.total_semesters, c.recommended_credits,
                   b.code AS branch_code, b.name AS branch_name,
                   COUNT(DISTINCT ms.id) AS subject_count,
                   COALESCE(SUM(ms.credits), 0) AS total_credits
            FROM model_curricula mc
            JOIN courses c ON mc.course_id = c.id
            JOIN branches b ON mc.branch_id = b.id
            LEFT JOIN model_subjects ms ON ms.curriculum_id = mc.id
            WHERE mc.id = @id
            GROUP BY mc.id
            """;
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadModelCurriculum(r) : null;
    }

    public int CreateModelCurriculum(int courseId, int branchId, string title, string academicYear, string version, string status, string? overview, int createdBy)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO model_curricula (course_id, branch_id, title, academic_year, version, status, overview, created_by)
            VALUES (@cid, @bid, @t, @y, @v, @st, @ov, @cb);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@cid", courseId);
        cmd.Parameters.AddWithValue("@bid", branchId);
        cmd.Parameters.AddWithValue("@t", title.Trim());
        cmd.Parameters.AddWithValue("@y", academicYear.Trim());
        cmd.Parameters.AddWithValue("@v", version.Trim());
        cmd.Parameters.AddWithValue("@st", status == "Published" ? "Published" : "Draft");
        cmd.Parameters.AddWithValue("@ov", (object?)overview?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@cb", createdBy);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void UpdateModelCurriculum(int id, string title, string academicYear, string version, string status, string? overview)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE model_curricula
            SET title = @t, academic_year = @y, version = @v, status = @st, overview = @ov
            WHERE id = @id
            """;
        cmd.Parameters.AddWithValue("@t", title.Trim());
        cmd.Parameters.AddWithValue("@y", academicYear.Trim());
        cmd.Parameters.AddWithValue("@v", version.Trim());
        cmd.Parameters.AddWithValue("@st", status == "Published" ? "Published" : "Draft");
        cmd.Parameters.AddWithValue("@ov", (object?)overview?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteModelCurriculum(int id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM model_curricula WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public List<SubjectItem> GetModelSubjects(int curriculumId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM model_subjects WHERE curriculum_id = @cid ORDER BY semester, subject_code";
        cmd.Parameters.AddWithValue("@cid", curriculumId);
        var list = new List<SubjectItem>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(ReadSubject(r, isInst: false));
        return list;
    }

    public void AddModelSubject(int curriculumId, int semester, string code, string name, string category, int l, int t, int p, double credits, string syllabus, string courseOutcomes, bool isElective)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO model_subjects
            (curriculum_id, semester, subject_code, subject_name, category, lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective)
            VALUES (@cid, @sem, @code, @name, @cat, @l, @t, @p, @cr, @syl, @cos, @el)
            """;
        cmd.Parameters.AddWithValue("@cid", curriculumId);
        cmd.Parameters.AddWithValue("@sem", semester);
        cmd.Parameters.AddWithValue("@code", code.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@name", name.Trim());
        cmd.Parameters.AddWithValue("@cat", category.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@l", l);
        cmd.Parameters.AddWithValue("@t", t);
        cmd.Parameters.AddWithValue("@p", p);
        cmd.Parameters.AddWithValue("@cr", credits);
        cmd.Parameters.AddWithValue("@syl", syllabus.Trim());
        cmd.Parameters.AddWithValue("@cos", courseOutcomes.Trim());
        cmd.Parameters.AddWithValue("@el", isElective ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public void UpdateModelSubject(int subjectId, int semester, string code, string name, string category, int l, int t, int p, double credits, string syllabus, string courseOutcomes, bool isElective)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE model_subjects
            SET semester = @sem, subject_code = @code, subject_name = @name, category = @cat,
                lecture_hours = @l, tutorial_hours = @t, practical_hours = @p,
                credits = @cr, syllabus = @syl, course_outcomes = @cos, is_elective = @el
            WHERE id = @id
            """;
        cmd.Parameters.AddWithValue("@sem", semester);
        cmd.Parameters.AddWithValue("@code", code.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@name", name.Trim());
        cmd.Parameters.AddWithValue("@cat", category.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@l", l);
        cmd.Parameters.AddWithValue("@t", t);
        cmd.Parameters.AddWithValue("@p", p);
        cmd.Parameters.AddWithValue("@cr", credits);
        cmd.Parameters.AddWithValue("@syl", syllabus.Trim());
        cmd.Parameters.AddWithValue("@cos", courseOutcomes.Trim());
        cmd.Parameters.AddWithValue("@el", isElective ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", subjectId);
        cmd.ExecuteNonQuery();
    }

    public void DeleteModelSubject(int subjectId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM model_subjects WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", subjectId);
        cmd.ExecuteNonQuery();
    }

    // ------------------------------------------------------------------
    // Institute Curricula & Customization
    // ------------------------------------------------------------------
    public List<InstituteCurriculum> GetInstituteCurricula(int? instituteUserId = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var sql = """
            SELECT ic.*, c.code AS course_code, c.name AS course_name, c.total_semesters, c.recommended_credits,
                   b.code AS branch_code, b.name AS branch_name,
                   mc.title AS base_title, u.institute_name, u.institute_code,
                   COUNT(isub.id) AS subject_count,
                   SUM(CASE WHEN isub.is_customized = 1 THEN 1 ELSE 0 END) AS customized_subjects,
                   COALESCE(SUM(isub.credits), 0) AS total_credits
            FROM institute_curricula ic
            JOIN courses c ON ic.course_id = c.id
            JOIN branches b ON ic.branch_id = b.id
            JOIN users u ON ic.institute_user_id = u.id
            LEFT JOIN model_curricula mc ON ic.base_curriculum_id = mc.id
            LEFT JOIN institute_subjects isub ON isub.institute_curriculum_id = ic.id
            WHERE 1=1
            """;
        if (instituteUserId.HasValue)
        {
            sql += " AND ic.institute_user_id = @uid";
            cmd.Parameters.AddWithValue("@uid", instituteUserId.Value);
        }
        sql += " GROUP BY ic.id ORDER BY ic.updated_at DESC";
        cmd.CommandText = sql;

        var list = new List<InstituteCurriculum>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(ReadInstituteCurriculum(r));
        return list;
    }

    public InstituteCurriculum? GetInstituteCurriculumById(int instCurrId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT ic.*, c.code AS course_code, c.name AS course_name, c.total_semesters, c.recommended_credits,
                   b.code AS branch_code, b.name AS branch_name,
                   mc.title AS base_title, u.institute_name, u.institute_code,
                   COUNT(isub.id) AS subject_count,
                   SUM(CASE WHEN isub.is_customized = 1 THEN 1 ELSE 0 END) AS customized_subjects,
                   COALESCE(SUM(isub.credits), 0) AS total_credits
            FROM institute_curricula ic
            JOIN courses c ON ic.course_id = c.id
            JOIN branches b ON ic.branch_id = b.id
            JOIN users u ON ic.institute_user_id = u.id
            LEFT JOIN model_curricula mc ON ic.base_curriculum_id = mc.id
            LEFT JOIN institute_subjects isub ON isub.institute_curriculum_id = ic.id
            WHERE ic.id = @id
            GROUP BY ic.id
            """;
        cmd.Parameters.AddWithValue("@id", instCurrId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadInstituteCurriculum(r) : null;
    }

    public int? AdoptModelCurriculum(int modelCurriculumId, PortalUser instituteUser, string? customTitle = null)
    {
        var model = GetModelCurriculumById(modelCurriculumId);
        if (model == null || model.Status != "Published")
            return null;

        var title = string.IsNullOrWhiteSpace(customTitle)
            ? $"{model.CourseCode} {model.BranchName} — {(string.IsNullOrWhiteSpace(instituteUser.InstituteCode) ? "Institute" : instituteUser.InstituteCode)} Customized Curriculum"
            : customTitle.Trim();

        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        int instCurrId;
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO institute_curricula
                (institute_user_id, base_curriculum_id, course_id, branch_id, custom_title, academic_year, customization_notes, status)
                VALUES (@uid, @bcid, @cid, @bid, @title, @yr, @notes, 'Draft');
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@uid", instituteUser.Id);
            cmd.Parameters.AddWithValue("@bcid", model.Id);
            cmd.Parameters.AddWithValue("@cid", model.CourseId);
            cmd.Parameters.AddWithValue("@bid", model.BranchId);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@yr", model.AcademicYear);
            cmd.Parameters.AddWithValue("@notes", $"Adopted from {model.Title} ({model.Version}). Ready for institute-level customization.");
            instCurrId = Convert.ToInt32(cmd.ExecuteScalar());
        }

        var subjects = GetModelSubjects(modelCurriculumId);
        foreach (var ms in subjects)
        {
            using var ins = conn.CreateCommand();
            ins.Transaction = tx;
            ins.CommandText = """
                INSERT INTO institute_subjects
                (institute_curriculum_id, base_subject_id, semester, subject_code, subject_name, category,
                 lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective, is_customized)
                VALUES (@icid, @bsid, @sem, @code, @name, @cat, @l, @t, @p, @cr, @syl, @cos, @el, 0)
                """;
            ins.Parameters.AddWithValue("@icid", instCurrId);
            ins.Parameters.AddWithValue("@bsid", ms.Id);
            ins.Parameters.AddWithValue("@sem", ms.Semester);
            ins.Parameters.AddWithValue("@code", ms.SubjectCode);
            ins.Parameters.AddWithValue("@name", ms.SubjectName);
            ins.Parameters.AddWithValue("@cat", ms.Category);
            ins.Parameters.AddWithValue("@l", ms.LectureHours);
            ins.Parameters.AddWithValue("@t", ms.TutorialHours);
            ins.Parameters.AddWithValue("@p", ms.PracticalHours);
            ins.Parameters.AddWithValue("@cr", ms.Credits);
            ins.Parameters.AddWithValue("@syl", ms.Syllabus);
            ins.Parameters.AddWithValue("@cos", ms.CourseOutcomes);
            ins.Parameters.AddWithValue("@el", ms.IsElective ? 1 : 0);
            ins.ExecuteNonQuery();
        }

        tx.Commit();
        return instCurrId;
    }

    public void UpdateInstituteCurriculumMeta(int instCurrId, int instituteUserId, string title, string year, string status, string? notes)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE institute_curricula
            SET custom_title = @t, academic_year = @y, status = @st, customization_notes = @n, updated_at = CURRENT_TIMESTAMP
            WHERE id = @id AND institute_user_id = @uid
            """;
        cmd.Parameters.AddWithValue("@t", title.Trim());
        cmd.Parameters.AddWithValue("@y", year.Trim());
        cmd.Parameters.AddWithValue("@st", status == "Active" ? "Active" : "Draft");
        cmd.Parameters.AddWithValue("@n", (object?)notes?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", instCurrId);
        cmd.Parameters.AddWithValue("@uid", instituteUserId);
        cmd.ExecuteNonQuery();
    }

    public void DeleteInstituteCurriculum(int instCurrId, int instituteUserId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM institute_curricula WHERE id = @id AND institute_user_id = @uid";
        cmd.Parameters.AddWithValue("@id", instCurrId);
        cmd.Parameters.AddWithValue("@uid", instituteUserId);
        cmd.ExecuteNonQuery();
    }

    public List<SubjectItem> GetInstituteSubjects(int instCurrId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM institute_subjects WHERE institute_curriculum_id = @icid ORDER BY semester, subject_code";
        cmd.Parameters.AddWithValue("@icid", instCurrId);
        var list = new List<SubjectItem>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(ReadSubject(r, isInst: true));
        return list;
    }

    public void AddInstituteSubject(int instCurrId, int semester, string code, string name, string category, int l, int t, int p, double credits, string syllabus, string courseOutcomes, bool isElective)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO institute_subjects
            (institute_curriculum_id, base_subject_id, semester, subject_code, subject_name, category,
             lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective, is_customized)
            VALUES (@icid, NULL, @sem, @code, @name, @cat, @l, @t, @p, @cr, @syl, @cos, @el, 1);
            UPDATE institute_curricula SET updated_at = CURRENT_TIMESTAMP WHERE id = @icid;
            """;
        cmd.Parameters.AddWithValue("@icid", instCurrId);
        cmd.Parameters.AddWithValue("@sem", semester);
        cmd.Parameters.AddWithValue("@code", code.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@name", name.Trim());
        cmd.Parameters.AddWithValue("@cat", category.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@l", l);
        cmd.Parameters.AddWithValue("@t", t);
        cmd.Parameters.AddWithValue("@p", p);
        cmd.Parameters.AddWithValue("@cr", credits);
        cmd.Parameters.AddWithValue("@syl", syllabus.Trim());
        cmd.Parameters.AddWithValue("@cos", courseOutcomes.Trim());
        cmd.Parameters.AddWithValue("@el", isElective ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public bool UpdateInstituteSubject(int subjId, int instituteUserId, int semester, string code, string name, string category, int l, int t, int p, double credits, string syllabus, string courseOutcomes, bool isElective)
    {
        using var conn = OpenConnection();
        using var check = conn.CreateCommand();
        check.CommandText = """
            SELECT isub.institute_curriculum_id
            FROM institute_subjects isub
            JOIN institute_curricula ic ON isub.institute_curriculum_id = ic.id
            WHERE isub.id = @sid AND ic.institute_user_id = @uid
            """;
        check.Parameters.AddWithValue("@sid", subjId);
        check.Parameters.AddWithValue("@uid", instituteUserId);
        var icIdObj = check.ExecuteScalar();
        if (icIdObj == null) return false;
        var icId = Convert.ToInt32(icIdObj);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE institute_subjects
            SET semester = @sem, subject_code = @code, subject_name = @name, category = @cat,
                lecture_hours = @l, tutorial_hours = @t, practical_hours = @p,
                credits = @cr, syllabus = @syl, course_outcomes = @cos, is_elective = @el, is_customized = 1
            WHERE id = @sid;
            UPDATE institute_curricula SET updated_at = CURRENT_TIMESTAMP WHERE id = @icid;
            """;
        cmd.Parameters.AddWithValue("@sem", semester);
        cmd.Parameters.AddWithValue("@code", code.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@name", name.Trim());
        cmd.Parameters.AddWithValue("@cat", category.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@l", l);
        cmd.Parameters.AddWithValue("@t", t);
        cmd.Parameters.AddWithValue("@p", p);
        cmd.Parameters.AddWithValue("@cr", credits);
        cmd.Parameters.AddWithValue("@syl", syllabus.Trim());
        cmd.Parameters.AddWithValue("@cos", courseOutcomes.Trim());
        cmd.Parameters.AddWithValue("@el", isElective ? 1 : 0);
        cmd.Parameters.AddWithValue("@sid", subjId);
        cmd.Parameters.AddWithValue("@icid", icId);
        cmd.ExecuteNonQuery();
        return true;
    }

    public bool DeleteInstituteSubject(int subjId, int instituteUserId)
    {
        using var conn = OpenConnection();
        using var check = conn.CreateCommand();
        check.CommandText = """
            SELECT isub.institute_curriculum_id
            FROM institute_subjects isub
            JOIN institute_curricula ic ON isub.institute_curriculum_id = ic.id
            WHERE isub.id = @sid AND ic.institute_user_id = @uid
            """;
        check.Parameters.AddWithValue("@sid", subjId);
        check.Parameters.AddWithValue("@uid", instituteUserId);
        var icIdObj = check.ExecuteScalar();
        if (icIdObj == null) return false;
        var icId = Convert.ToInt32(icIdObj);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            DELETE FROM institute_subjects WHERE id = @sid;
            UPDATE institute_curricula SET updated_at = CURRENT_TIMESTAMP WHERE id = @icid;
            """;
        cmd.Parameters.AddWithValue("@sid", subjId);
        cmd.Parameters.AddWithValue("@icid", icId);
        cmd.ExecuteNonQuery();
        return true;
    }

    public double GetModelTotalCredits(int modelCurriculumId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(credits), 0) FROM model_subjects WHERE curriculum_id = @id";
        cmd.Parameters.AddWithValue("@id", modelCurriculumId);
        return Convert.ToDouble(cmd.ExecuteScalar());
    }

    public static Dictionary<int, List<SubjectItem>> GroupBySemester(IEnumerable<SubjectItem> subjects)
    {
        return subjects
            .GroupBy(s => s.Semester)
            .OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => g.ToList());
    }

    // ------------------------------------------------------------------
    // Row Readers
    // ------------------------------------------------------------------
    private static PortalUser ReadUser(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("id")),
        FullName = r.GetString(r.GetOrdinal("full_name")),
        Email = r.GetString(r.GetOrdinal("email")),
        PasswordHash = r.GetString(r.GetOrdinal("password_hash")),
        Role = r.GetString(r.GetOrdinal("role")),
        InstituteName = r.IsDBNull(r.GetOrdinal("institute_name")) ? null : r.GetString(r.GetOrdinal("institute_name")),
        InstituteCode = r.IsDBNull(r.GetOrdinal("institute_code")) ? null : r.GetString(r.GetOrdinal("institute_code")),
        City = r.IsDBNull(r.GetOrdinal("city")) ? null : r.GetString(r.GetOrdinal("city")),
        State = r.IsDBNull(r.GetOrdinal("state")) ? null : r.GetString(r.GetOrdinal("state")),
        AffiliatedUniversity = r.IsDBNull(r.GetOrdinal("affiliated_university")) ? null : r.GetString(r.GetOrdinal("affiliated_university"))
    };

    private static ModelCurriculum ReadModelCurriculum(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("id")),
        CourseId = r.GetInt32(r.GetOrdinal("course_id")),
        BranchId = r.GetInt32(r.GetOrdinal("branch_id")),
        CourseCode = r.GetString(r.GetOrdinal("course_code")),
        CourseName = r.GetString(r.GetOrdinal("course_name")),
        TotalSemesters = r.GetInt32(r.GetOrdinal("total_semesters")),
        RecommendedCredits = r.GetInt32(r.GetOrdinal("recommended_credits")),
        BranchCode = r.GetString(r.GetOrdinal("branch_code")),
        BranchName = r.GetString(r.GetOrdinal("branch_name")),
        Title = r.GetString(r.GetOrdinal("title")),
        AcademicYear = r.GetString(r.GetOrdinal("academic_year")),
        Version = r.GetString(r.GetOrdinal("version")),
        Status = r.GetString(r.GetOrdinal("status")),
        Overview = r.IsDBNull(r.GetOrdinal("overview")) ? null : r.GetString(r.GetOrdinal("overview")),
        SubjectCount = r.GetInt32(r.GetOrdinal("subject_count")),
        TotalCredits = Convert.ToDouble(r.GetValue(r.GetOrdinal("total_credits")))
    };

    private static InstituteCurriculum ReadInstituteCurriculum(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("id")),
        InstituteUserId = r.GetInt32(r.GetOrdinal("institute_user_id")),
        BaseCurriculumId = r.IsDBNull(r.GetOrdinal("base_curriculum_id")) ? null : r.GetInt32(r.GetOrdinal("base_curriculum_id")),
        CourseId = r.GetInt32(r.GetOrdinal("course_id")),
        BranchId = r.GetInt32(r.GetOrdinal("branch_id")),
        CourseCode = r.GetString(r.GetOrdinal("course_code")),
        CourseName = r.GetString(r.GetOrdinal("course_name")),
        TotalSemesters = r.GetInt32(r.GetOrdinal("total_semesters")),
        RecommendedCredits = r.GetInt32(r.GetOrdinal("recommended_credits")),
        BranchCode = r.GetString(r.GetOrdinal("branch_code")),
        BranchName = r.GetString(r.GetOrdinal("branch_name")),
        CustomTitle = r.GetString(r.GetOrdinal("custom_title")),
        AcademicYear = r.GetString(r.GetOrdinal("academic_year")),
        CustomizationNotes = r.IsDBNull(r.GetOrdinal("customization_notes")) ? null : r.GetString(r.GetOrdinal("customization_notes")),
        Status = r.GetString(r.GetOrdinal("status")),
        BaseTitle = r.IsDBNull(r.GetOrdinal("base_title")) ? null : r.GetString(r.GetOrdinal("base_title")),
        InstituteName = r.IsDBNull(r.GetOrdinal("institute_name")) ? null : r.GetString(r.GetOrdinal("institute_name")),
        InstituteCode = r.IsDBNull(r.GetOrdinal("institute_code")) ? null : r.GetString(r.GetOrdinal("institute_code")),
        SubjectCount = r.GetInt32(r.GetOrdinal("subject_count")),
        CustomizedSubjects = r.IsDBNull(r.GetOrdinal("customized_subjects")) ? 0 : Convert.ToInt32(r.GetValue(r.GetOrdinal("customized_subjects"))),
        TotalCredits = Convert.ToDouble(r.GetValue(r.GetOrdinal("total_credits")))
    };

    private static SubjectItem ReadSubject(SqliteDataReader r, bool isInst) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("id")),
        ParentCurriculumId = r.GetInt32(r.GetOrdinal(isInst ? "institute_curriculum_id" : "curriculum_id")),
        BaseSubjectId = isInst && !r.IsDBNull(r.GetOrdinal("base_subject_id")) ? r.GetInt32(r.GetOrdinal("base_subject_id")) : null,
        Semester = r.GetInt32(r.GetOrdinal("semester")),
        SubjectCode = r.GetString(r.GetOrdinal("subject_code")),
        SubjectName = r.GetString(r.GetOrdinal("subject_name")),
        Category = r.GetString(r.GetOrdinal("category")),
        LectureHours = r.GetInt32(r.GetOrdinal("lecture_hours")),
        TutorialHours = r.GetInt32(r.GetOrdinal("tutorial_hours")),
        PracticalHours = r.GetInt32(r.GetOrdinal("practical_hours")),
        Credits = Convert.ToDouble(r.GetValue(r.GetOrdinal("credits"))),
        Syllabus = r.GetString(r.GetOrdinal("syllabus")),
        CourseOutcomes = r.GetString(r.GetOrdinal("course_outcomes")),
        IsElective = r.GetInt32(r.GetOrdinal("is_elective")) == 1,
        IsCustomized = isInst && r.GetInt32(r.GetOrdinal("is_customized")) == 1
    };
}

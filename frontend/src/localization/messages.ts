export const locales = ["es", "en"] as const;

export type Locale = (typeof locales)[number];

export function isLocale(value: string): value is Locale {
  return locales.some((locale) => locale === value);
}

type Messages = {
  heading: string;
  homeHeading: string;
  heroGreeting: string;
  heroStatement: string;
  heroDescription: string;
  exploreProjects: string;
  projectsNavigation: string;
  storyHeading: string;
  storyDescription: string;
  storyExampleLabel: string;
  storyControlsLabel: string;
  storyPrevious: string;
  storyNext: string;
  storyListLabel: string;
  aiHeading: string;
  aiDescription: string;
  aiChatGptStatus: string;
  aiClaudeStatus: string;
  assistantLabel: string;
  questionExamples: readonly string[];
  questionLabel: string;
  questionUnavailable: string;
  questionChecking: string;
  conversationSend: string;
  conversationSending: string;
  conversationStages: Record<"retrieving" | "generating" | "validating", string>;
  conversationCancel: string;
  conversationCancelled: string;
  conversationRetry: string;
  conversationReset: string;
  conversationResetDone: string;
  conversationYou: string;
  conversationAssistant: string;
  conversationHistoryLabel: string;
  conversationSourcesLabel: string;
  conversationSuggestionsLabel: string;
  conversationPassages: string;
  conversationClarifySubject: string;
  conversationChecksLabel: string;
  conversationChecks: Partial<Record<string, string>>;
  conversationBusyRetry: string;
  conversationBusyRetryOne: string;
  conversationOutcomes: Record<
    "insufficient_knowledge" | "out_of_scope" | "restricted" | "unavailable",
    string
  >;
  conversationFailures: Record<
    | "invalid_request"
    | "message_too_large"
    | "session_expired"
    | "request_in_progress"
    | "rate_limited"
    | "busy"
    | "unavailable"
    | "timeout"
    | "configuration"
    | "interrupted"
    | "provider_limited",
    string
  >;
  featuredProjectsHeading: string;
  featuredProjectsEmpty: string;
  featuredProjectsUnavailable: string;
  description: string;
  languageLabel: string;
  alternateLanguage: string;
  skipLink: string;
  navigationLabel: string;
  home: string;
  footer: string;
  themeLabel: string;
  themeOptions: Record<"system" | "light" | "dark", string>;
  adminLoginHeading: string;
  adminLoginDescription: string;
  adminSignIn: string;
  adminUnavailable: string;
  adminLoginDenied: string;
  adminSessionExpired: string;
  adminMfaHeading: string;
  adminMfaDescription: string;
  adminMfaCodeLabel: string;
  adminMfaSubmit: string;
  adminMfaVerifying: string;
  adminMfaChecking: string;
  adminMfaInvalid: string;
  adminMfaReused: string;
  adminMfaLocked: string;
  adminMfaExpired: string;
  adminMfaUnavailable: string;
  adminMfaRetrySignIn: string;
  adminWorkspaceHeading: string;
  adminSignedInAs: string;
  adminLogout: string;
  adminLoggingOut: string;
  adminLogoutFailed: string;
  adminSessionChecking: string;
  adminSessionUnavailable: string;
  adminRetry: string;
  adminContentHeading: string;
  adminDocumentsHeading: string;
  adminBackToDocuments: string;
  adminDocumentsLoading: string;
  adminDocumentsEmpty: string;
  adminDocumentsEmptyPage: string;
  adminDocumentsUnavailable: string;
  adminDocumentsFailed: string;
  adminDocumentsUnauthorized: string;
  adminDocumentsRateLimited: string;
  adminDocumentsPagination: string;
  adminDocumentsPrevious: string;
  adminDocumentsNext: string;
  adminDocumentLocale: string;
  adminLatestRevision: string;
  adminActiveRevision: string;
  adminNoActiveRevision: string;
  adminPublicationStatus: string;
  adminRevisionStateDraft: string;
  adminRevisionStateApproved: string;
  adminRevisionStateIndexed: string;
  adminRevisionStatePublished: string;
  adminPublicationNotPublished: string;
  adminPublicationPublished: string;
  adminPublicationRetracted: string;
  adminUploadHeading: string;
  adminUploadRevision: string;
  adminUploadRevisionHint: string;
  adminDocumentTitle: string;
  adminSourceReference: string;
  adminDocumentFile: string;
  adminImportDocument: string;
  adminImportingDocument: string;
  adminInvalidTitle: string;
  adminInvalidLocale: string;
  adminSourceTooLong: string;
  adminFileRequired: string;
  adminInvalidFileType: string;
  adminFileTooLarge: string;
  adminInvalidEncoding: string;
  adminInvalidProjectMetadata: string;
  adminInvalidDocument: string;
  adminIdempotencyConflict: string;
  adminImportUnavailable: string;
  adminImportFailed: string;
  adminReviewHeading: string;
  adminDocumentContent: string;
  adminRevisionCreated: string;
  adminRevisionNumber: string;
  adminRevisionApproved: string;
  adminRevisionIndexed: string;
  adminRevisionNotApproved: string;
  adminRevisionNotIndexed: string;
  adminRevisionPublished: string;
  adminRevisionNotPublished: string;
  adminRevisionNotFound: string;
  adminReviewUnavailable: string;
  adminReviewFailed: string;
  adminLifecycleActions: string;
  adminPublishRevision: string;
  adminPublishingRevision: string;
  adminReindexRevision: string;
  adminReindexingRevision: string;
  adminRetractDocument: string;
  adminRetractingDocument: string;
  adminConfirmPublish: string;
  adminConfirmRetraction: string;
  adminPublishConfirmationText: string;
  adminRetractConfirmationText: string;
  adminCancel: string;
  adminConfirmPublishAction: string;
  adminConfirmRetractionAction: string;
  adminPublishedResult: string;
  adminReindexStaged: string;
  adminReviewStagedDraft: string;
  adminRetractedResult: string;
  adminApprovalRejected: string;
  adminIndexingRejected: string;
  adminPublicationRejected: string;
  adminProjectIdConflict: string;
  adminOperationConflict: string;
  adminReindexNeedsApproval: string;
  adminDocumentNotFound: string;
  adminOperationInProgress: string;
  adminLifecycleUnavailable: string;
  adminLifecycleFailed: string;
};

export const messages = {
  es: {
    heading: "Portfolio en desarrollo",
    homeHeading: "Pregúntame",
    heroGreeting: "Hola, soy Saül.",
    heroStatement: "Construyo ideas.",
    heroDescription:
      "Desarrollo software, diseño arquitecturas y exploro cómo la inteligencia artificial puede resolver problemas reales.",
    exploreProjects: "Explorar proyectos",
    projectsNavigation: "Proyectos",
    storyHeading: "Mi historia",
    storyDescription: "Avanza de hito en hito y mira cómo crece el personaje por el camino.",
    storyExampleLabel: "Contenido de ejemplo",
    storyControlsLabel: "Recorrer los hitos",
    storyPrevious: "Anterior",
    storyNext: "Siguiente",
    storyListLabel: "Ver todos los hitos en una lista",
    aiHeading: "Conecta con tu IA",
    aiDescription:
      "Explora el concepto de este portfolio desde asistentes compatibles gracias a MCP, un estándar para conectar aplicaciones con IA.",
    aiChatGptStatus: "ChatGPT · Vista previa verificada",
    aiClaudeStatus: "Claude · Verificación pendiente",
    assistantLabel: "Conoce a Saül",
    questionExamples: [
      "¿Qué proyectos has creado?",
      "¿Qué tecnologías utilizas?",
      "¿Cómo trabajas con IA?",
    ],
    questionLabel: "¿Qué quieres saber sobre mí?",
    questionUnavailable: "El asistente todavía no está disponible.",
    questionChecking: "Comprobando la disponibilidad del asistente…",
    conversationSend: "Enviar",
    conversationSending: "Esperando la respuesta…",
    conversationStages: {
      retrieving: "Buscando en la información publicada…",
      generating: "Redactando la respuesta…",
      validating: "Comprobando la respuesta y sus fuentes…",
    },
    conversationCancel: "Cancelar",
    conversationCancelled: "Solicitud cancelada. Puedes reintentarla o editar tu pregunta.",
    conversationRetry: "Reintentar",
    conversationReset: "Empezar de nuevo",
    conversationResetDone: "Conversación borrada.",
    conversationYou: "Tú",
    conversationAssistant: "Asistente",
    conversationHistoryLabel: "Conversación",
    conversationSourcesLabel: "Fuentes",
    conversationSuggestionsLabel: "Preguntas sugeridas",
    conversationPassages: "({count} fragmentos)",
    conversationClarifySubject:
      "¿A qué proyecto te refieres? Escribe su nombre para que pueda buscarlo.",
    conversationChecksLabel: "Cómo se ha comprobado esta respuesta",
    conversationChecks: {
      "scope.in_scope": "La pregunta trata sobre este portfolio.",
      "scope.out_of_scope": "La pregunta queda fuera de este portfolio.",
      "scope.restricted": "La solicitud está restringida.",
      "knowledge.supported": "Se ha encontrado información publicada que la respalda.",
      "knowledge.insufficient": "No hay suficiente información publicada.",
      "knowledge.unavailable": "No se pudo consultar la información publicada.",
      "response.completed": "La respuesta y sus fuentes se han validado.",
      "response.cancelled": "La respuesta se canceló.",
      "response.unavailable": "No se pudo generar la respuesta.",
    },
    conversationBusyRetry: "Inténtalo de nuevo en {seconds} segundos.",
    conversationBusyRetryOne: "Inténtalo de nuevo en 1 segundo.",
    conversationOutcomes: {
      insufficient_knowledge:
        "No tengo suficiente información publicada para responder a esto con fiabilidad.",
      out_of_scope: "Esa pregunta queda fuera de lo que este asistente puede tratar.",
      restricted: "No puedo ayudar con esa solicitud.",
      unavailable: "El asistente no está disponible en este momento.",
    },
    conversationFailures: {
      invalid_request: "No se pudo enviar la pregunta. Revísala e inténtalo de nuevo.",
      message_too_large: "La pregunta es demasiado larga. Acórtala e inténtalo de nuevo.",
      session_expired: "La conversación ha caducado. Reintenta para empezar una nueva.",
      request_in_progress: "La pregunta anterior todavía se está procesando. Espera un momento.",
      rate_limited: "Hay demasiadas solicitudes. Espera un momento antes de volver a intentarlo.",
      busy: "El asistente está ocupado ahora mismo.",
      unavailable: "El asistente no está disponible en este momento.",
      timeout: "La respuesta ha tardado demasiado. Puedes reintentarlo.",
      configuration:
        "El asistente tiene un problema de configuración. Reintentar no lo solucionará.",
      interrupted: "La conexión se cortó antes de recibir la respuesta. Puedes reintentarlo.",
      provider_limited: "El asistente ha alcanzado su límite de uso por ahora.",
    },
    featuredProjectsHeading: "Proyectos destacados",
    featuredProjectsEmpty: "Los proyectos se publicarán próximamente.",
    featuredProjectsUnavailable: "Los proyectos no están disponibles en este momento.",
    description: "Esta es la base técnica del portfolio.",
    languageLabel: "Idioma",
    alternateLanguage: "English",
    skipLink: "Saltar al contenido",
    navigationLabel: "Navegación principal",
    home: "Inicio",
    footer: "Portfolio en desarrollo",
    themeLabel: "Tema",
    themeOptions: { system: "Sistema", light: "Claro", dark: "Oscuro" },
    adminLoginHeading: "Acceso de administración",
    adminLoginDescription: "Inicia sesión con la cuenta autorizada del propietario.",
    adminSignIn: "Continuar con GitHub",
    adminUnavailable: "El acceso de administración no está disponible.",
    adminLoginDenied: "No se pudo verificar el acceso del administrador.",
    adminSessionExpired: "La sesión ha caducado. Inicia sesión de nuevo.",
    adminMfaHeading: "Verificación en dos pasos",
    adminMfaDescription: "Introduce el código de seis cifras de tu aplicación de autenticación.",
    adminMfaCodeLabel: "Código de autenticación",
    adminMfaSubmit: "Verificar código",
    adminMfaVerifying: "Verificando…",
    adminMfaChecking: "Preparando la verificación…",
    adminMfaInvalid: "El código no es válido. Compruébalo e inténtalo de nuevo.",
    adminMfaReused: "Ese código ya se ha utilizado. Espera al siguiente código.",
    adminMfaLocked: "Demasiados intentos. Espera antes de volver a intentarlo.",
    adminMfaExpired: "La verificación ha caducado. Inicia sesión de nuevo.",
    adminMfaUnavailable: "La verificación no está disponible en este momento.",
    adminMfaRetrySignIn: "Volver a iniciar sesión",
    adminWorkspaceHeading: "Administración privada",
    adminSignedInAs: "Sesión iniciada como",
    adminLogout: "Cerrar sesión",
    adminLoggingOut: "Cerrando sesión…",
    adminLogoutFailed: "No se pudo cerrar la sesión. Inténtalo de nuevo.",
    adminSessionChecking: "Verificando la sesión…",
    adminSessionUnavailable: "El servicio de administración no está disponible.",
    adminRetry: "Reintentar",
    adminContentHeading: "Gestión documental",
    adminDocumentsHeading: "Documentos",
    adminBackToDocuments: "Volver a todos los documentos",
    adminDocumentsLoading: "Cargando documentos…",
    adminDocumentsEmpty: "Todavía no hay documentos.",
    adminDocumentsEmptyPage: "No hay documentos en esta página.",
    adminDocumentsUnavailable: "La lista documental no está disponible.",
    adminDocumentsFailed: "No se pudo cargar la lista documental.",
    adminDocumentsUnauthorized: "Tu sesión ya no tiene acceso a esta lista.",
    adminDocumentsRateLimited: "Demasiadas solicitudes. Espera un momento antes de reintentar.",
    adminDocumentsPagination: "Paginación de documentos",
    adminDocumentsPrevious: "Anterior",
    adminDocumentsNext: "Siguiente",
    adminDocumentLocale: "Idioma",
    adminLatestRevision: "Última revisión",
    adminActiveRevision: "Revisión publicada",
    adminNoActiveRevision: "Ninguna",
    adminPublicationStatus: "Estado de publicación",
    adminRevisionStateDraft: "Borrador",
    adminRevisionStateApproved: "Aprobada",
    adminRevisionStateIndexed: "Indexada",
    adminRevisionStatePublished: "Publicada",
    adminPublicationNotPublished: "No publicada",
    adminPublicationPublished: "Publicada",
    adminPublicationRetracted: "Retirada",
    adminUploadHeading: "Importar documento",
    adminUploadRevision: "Subir nueva versión",
    adminUploadRevisionHint:
      "La nueva versión se guardará como borrador. La versión publicada seguirá disponible hasta que publiques la nueva.",
    adminDocumentTitle: "Título",
    adminSourceReference: "Referencia de origen (opcional)",
    adminDocumentFile: "Archivo Markdown o de texto",
    adminImportDocument: "Importar documento",
    adminImportingDocument: "Importando documento…",
    adminInvalidTitle: "Escribe un título de hasta 200 caracteres.",
    adminInvalidLocale: "Selecciona un idioma válido.",
    adminSourceTooLong: "La referencia de origen no puede superar los 2000 caracteres.",
    adminFileRequired: "Selecciona un archivo para importar.",
    adminInvalidFileType: "Elige un archivo Markdown o de texto sin formato.",
    adminFileTooLarge: "El archivo no puede superar los 256 KiB.",
    adminInvalidEncoding: "El archivo debe tener una codificación UTF-8 válida.",
    adminInvalidProjectMetadata: "Revisa los metadatos del proyecto al principio del documento.",
    adminInvalidDocument: "Revisa los datos y el contenido del documento.",
    adminIdempotencyConflict:
      "La solicitud cambió. Vuelve a enviarla para crear una nueva revisión.",
    adminImportUnavailable: "El servicio documental no está disponible. Inténtalo más tarde.",
    adminImportFailed: "No se pudo importar el documento. Inténtalo de nuevo.",
    adminReviewHeading: "Revisión del documento",
    adminDocumentContent: "Contenido del documento",
    adminRevisionCreated: "Creada",
    adminRevisionNumber: "Número de revisión",
    adminRevisionApproved: "Aprobada",
    adminRevisionIndexed: "Indexada",
    adminRevisionNotApproved: "Pendiente de aprobación",
    adminRevisionNotIndexed: "Pendiente de indexación",
    adminRevisionPublished: "Publicada",
    adminRevisionNotPublished: "No publicada",
    adminRevisionNotFound: "No se encontró esta revisión.",
    adminReviewUnavailable: "El servicio documental no está disponible.",
    adminReviewFailed: "No se pudo cargar la revisión.",
    adminLifecycleActions: "Publicación y revisiones",
    adminPublishRevision: "Publicar revisión",
    adminPublishingRevision: "Publicando revisión…",
    adminReindexRevision: "Reindexar documento",
    adminReindexingRevision: "Reindexando documento…",
    adminRetractDocument: "Retirar documento",
    adminRetractingDocument: "Retirando documento…",
    adminConfirmPublish: "Confirmar publicación",
    adminConfirmRetraction: "Confirmar retirada",
    adminPublishConfirmationText:
      "La revisión se aprobará, indexará y publicará para las lecturas públicas.",
    adminRetractConfirmationText:
      "El documento dejará de estar disponible en las lecturas públicas. Su historial se conservará.",
    adminCancel: "Cancelar",
    adminConfirmPublishAction: "Confirmar publicación",
    adminConfirmRetractionAction: "Confirmar retirada",
    adminPublishedResult: "Revisión publicada.",
    adminReindexStaged:
      "La nueva revisión está lista como borrador. La revisión publicada actual seguirá activa hasta que publiques el borrador.",
    adminReviewStagedDraft: "Revisar borrador preparado",
    adminRetractedResult: "Documento retirado.",
    adminApprovalRejected: "No se pudo aprobar la revisión.",
    adminIndexingRejected: "No se pudo indexar la revisión.",
    adminPublicationRejected: "No se pudo publicar la revisión.",
    adminProjectIdConflict: "Ya existe un proyecto publicado con este identificador.",
    adminOperationConflict: "El documento ha cambiado. Actualiza la página e inténtalo de nuevo.",
    adminReindexNeedsApproval: "Aprueba la revisión antes de preparar otra.",
    adminDocumentNotFound: "No se encontró el documento.",
    adminOperationInProgress: "La operación sigue en curso. Espera antes de volver a intentarlo.",
    adminLifecycleUnavailable: "El servicio documental no está disponible.",
    adminLifecycleFailed: "No se pudo completar la operación.",
  },
  en: {
    heading: "Portfolio in development",
    homeHeading: "Ask me",
    heroGreeting: "Hi, I’m Saül.",
    heroStatement: "I build ideas.",
    heroDescription:
      "I develop software, design architectures and explore how artificial intelligence can solve real problems.",
    exploreProjects: "Explore projects",
    projectsNavigation: "Projects",
    storyHeading: "My story",
    storyDescription:
      "Move from milestone to milestone and watch the character grow along the way.",
    storyExampleLabel: "Example content",
    storyControlsLabel: "Browse the milestones",
    storyPrevious: "Previous",
    storyNext: "Next",
    storyListLabel: "See every milestone as a list",
    aiHeading: "Connect with your AI",
    aiDescription:
      "Explore the portfolio concept through compatible assistants with MCP, a standard for connecting applications to AI.",
    aiChatGptStatus: "ChatGPT · Preview verified",
    aiClaudeStatus: "Claude · Verification pending",
    assistantLabel: "Meet Saül",
    questionExamples: [
      "What have you built?",
      "Which technologies do you use?",
      "How do you work with AI?",
    ],
    questionLabel: "What would you like to know about me?",
    questionUnavailable: "The assistant is not available yet.",
    questionChecking: "Checking assistant availability…",
    conversationSend: "Send",
    conversationSending: "Waiting for the answer…",
    conversationStages: {
      retrieving: "Searching published information…",
      generating: "Writing the answer…",
      validating: "Checking the answer and its sources…",
    },
    conversationCancel: "Cancel",
    conversationCancelled: "Request cancelled. You can retry or edit your question.",
    conversationRetry: "Retry",
    conversationReset: "Start over",
    conversationResetDone: "Conversation cleared.",
    conversationYou: "You",
    conversationAssistant: "Assistant",
    conversationHistoryLabel: "Conversation",
    conversationSourcesLabel: "Sources",
    conversationSuggestionsLabel: "Suggested questions",
    conversationPassages: "({count} passages)",
    conversationClarifySubject: "Which project do you mean? Type its name so I can look it up.",
    conversationChecksLabel: "How this answer was checked",
    conversationChecks: {
      "scope.in_scope": "The question is about this portfolio.",
      "scope.out_of_scope": "The question is outside this portfolio.",
      "scope.restricted": "The request is restricted.",
      "knowledge.supported": "Published information supporting it was found.",
      "knowledge.insufficient": "There is not enough published information.",
      "knowledge.unavailable": "Published information could not be read.",
      "response.completed": "The answer and its sources were validated.",
      "response.cancelled": "The answer was cancelled.",
      "response.unavailable": "The answer could not be generated.",
    },
    conversationBusyRetry: "Try again in {seconds} seconds.",
    conversationBusyRetryOne: "Try again in 1 second.",
    conversationOutcomes: {
      insufficient_knowledge: "I do not have enough published information to answer this reliably.",
      out_of_scope: "That question is outside what this assistant can discuss.",
      restricted: "I cannot help with that request.",
      unavailable: "The assistant is not available right now.",
    },
    conversationFailures: {
      invalid_request: "The question could not be sent. Check it and try again.",
      message_too_large: "The question is too long. Shorten it and try again.",
      session_expired: "The conversation expired. Retry to start a new one.",
      request_in_progress: "The previous question is still being processed. Wait a moment.",
      rate_limited: "There are too many requests. Wait a moment before trying again.",
      busy: "The assistant is busy right now.",
      unavailable: "The assistant is not available right now.",
      timeout: "The answer took too long. You can retry.",
      configuration: "The assistant has a configuration problem. Retrying will not fix it.",
      interrupted: "The connection ended before the answer arrived. You can retry.",
      provider_limited: "The assistant has reached its usage limit for now.",
    },
    featuredProjectsHeading: "Featured projects",
    featuredProjectsEmpty: "Projects will be published soon.",
    featuredProjectsUnavailable: "Projects are currently unavailable.",
    description: "This is the technical foundation of the portfolio.",
    languageLabel: "Language",
    alternateLanguage: "Español",
    skipLink: "Skip to content",
    navigationLabel: "Main navigation",
    home: "Home",
    footer: "Portfolio in development",
    themeLabel: "Theme",
    themeOptions: { system: "System", light: "Light", dark: "Dark" },
    adminLoginHeading: "Administrator sign-in",
    adminLoginDescription: "Sign in with the owner's authorized account.",
    adminSignIn: "Continue with GitHub",
    adminUnavailable: "Administration is not available.",
    adminLoginDenied: "Administrator access could not be verified.",
    adminSessionExpired: "Your session has expired. Sign in again.",
    adminMfaHeading: "Two-step verification",
    adminMfaDescription: "Enter the six-digit code from your authenticator app.",
    adminMfaCodeLabel: "Authentication code",
    adminMfaSubmit: "Verify code",
    adminMfaVerifying: "Verifying…",
    adminMfaChecking: "Preparing verification…",
    adminMfaInvalid: "That code is not valid. Check it and try again.",
    adminMfaReused: "That code has already been used. Wait for the next code.",
    adminMfaLocked: "Too many attempts. Wait before trying again.",
    adminMfaExpired: "Verification has expired. Sign in again.",
    adminMfaUnavailable: "Verification is currently unavailable.",
    adminMfaRetrySignIn: "Return to sign in",
    adminWorkspaceHeading: "Private administration",
    adminSignedInAs: "Signed in as",
    adminLogout: "Sign out",
    adminLoggingOut: "Signing out…",
    adminLogoutFailed: "Could not sign out. Please try again.",
    adminSessionChecking: "Checking your session…",
    adminSessionUnavailable: "The administration service is not available.",
    adminRetry: "Try again",
    adminContentHeading: "Document management",
    adminDocumentsHeading: "Documents",
    adminBackToDocuments: "Back to all documents",
    adminDocumentsLoading: "Loading documents…",
    adminDocumentsEmpty: "There are no documents yet.",
    adminDocumentsEmptyPage: "There are no documents on this page.",
    adminDocumentsUnavailable: "The document list is unavailable.",
    adminDocumentsFailed: "The document list could not be loaded.",
    adminDocumentsUnauthorized: "Your session no longer has access to this list.",
    adminDocumentsRateLimited: "Too many requests. Wait a moment before trying again.",
    adminDocumentsPagination: "Document pagination",
    adminDocumentsPrevious: "Previous",
    adminDocumentsNext: "Next",
    adminDocumentLocale: "Language",
    adminLatestRevision: "Latest revision",
    adminActiveRevision: "Published revision",
    adminNoActiveRevision: "None",
    adminPublicationStatus: "Publication status",
    adminRevisionStateDraft: "Draft",
    adminRevisionStateApproved: "Approved",
    adminRevisionStateIndexed: "Indexed",
    adminRevisionStatePublished: "Published",
    adminPublicationNotPublished: "Not published",
    adminPublicationPublished: "Published",
    adminPublicationRetracted: "Retracted",
    adminUploadHeading: "Import document",
    adminUploadRevision: "Upload new version",
    adminUploadRevisionHint:
      "The new version will be saved as a draft. The published version remains available until you publish the new one.",
    adminDocumentTitle: "Title",
    adminSourceReference: "Source reference (optional)",
    adminDocumentFile: "Markdown or text file",
    adminImportDocument: "Import document",
    adminImportingDocument: "Importing document…",
    adminInvalidTitle: "Enter a title of no more than 200 characters.",
    adminInvalidLocale: "Choose a supported language.",
    adminSourceTooLong: "The source reference cannot exceed 2000 characters.",
    adminFileRequired: "Choose a file to import.",
    adminInvalidFileType: "Choose a Markdown or plain-text file.",
    adminFileTooLarge: "The file cannot exceed 256 KiB.",
    adminInvalidEncoding: "The file must use valid UTF-8 encoding.",
    adminInvalidProjectMetadata: "Review the project metadata at the start of the document.",
    adminInvalidDocument: "Review the document details and content.",
    adminIdempotencyConflict: "The request changed. Submit again to create a new revision.",
    adminImportUnavailable: "The document service is unavailable. Try again later.",
    adminImportFailed: "The document could not be imported. Please try again.",
    adminReviewHeading: "Document review",
    adminDocumentContent: "Document content",
    adminRevisionCreated: "Created",
    adminRevisionNumber: "Revision number",
    adminRevisionApproved: "Approved",
    adminRevisionIndexed: "Indexed",
    adminRevisionNotApproved: "Not approved",
    adminRevisionNotIndexed: "Not indexed",
    adminRevisionPublished: "Published",
    adminRevisionNotPublished: "Not published",
    adminRevisionNotFound: "This revision was not found.",
    adminReviewUnavailable: "The document service is unavailable.",
    adminReviewFailed: "The revision could not be loaded.",
    adminLifecycleActions: "Document lifecycle actions",
    adminPublishRevision: "Publish revision",
    adminPublishingRevision: "Publishing revision…",
    adminReindexRevision: "Reindex document",
    adminReindexingRevision: "Reindexing document…",
    adminRetractDocument: "Retract document",
    adminRetractingDocument: "Retracting document…",
    adminConfirmPublish: "Confirm publication",
    adminConfirmRetraction: "Confirm retraction",
    adminPublishConfirmationText:
      "This revision will be approved, indexed and published for public reads.",
    adminRetractConfirmationText:
      "This document will no longer appear in public reads. Its revision history will remain.",
    adminCancel: "Cancel",
    adminConfirmPublishAction: "Confirm publish",
    adminConfirmRetractionAction: "Confirm retraction",
    adminPublishedResult: "Revision published.",
    adminReindexStaged:
      "A new draft is ready. The current published revision remains active until you publish the draft.",
    adminReviewStagedDraft: "Review staged draft",
    adminRetractedResult: "Document retracted.",
    adminApprovalRejected: "The revision could not be approved.",
    adminIndexingRejected: "The revision could not be indexed.",
    adminPublicationRejected: "The revision could not be published.",
    adminProjectIdConflict: "A published project already uses this project identifier.",
    adminOperationConflict: "The document changed. Refresh and try again.",
    adminReindexNeedsApproval: "Approve the revision before staging another one.",
    adminDocumentNotFound: "This document was not found.",
    adminOperationInProgress: "The operation is still in progress. Wait before retrying.",
    adminLifecycleUnavailable: "The document service is unavailable.",
    adminLifecycleFailed: "The operation could not be completed.",
  },
} satisfies Record<Locale, Messages>;

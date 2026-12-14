interface AdminSectionPageProps {
	title: string;
	description: string;
}

export function AdminSectionPage({
	title,
	description,
}: AdminSectionPageProps) {
	return (
		<section>
			<h2>{title}</h2>
			<p>{description}</p>
		</section>
	);
}
<?xml version="1.0" encoding="utf-8"?>
<!-- Optional NavalDLC settlements only. Transform existing attributes before
     settlements.xml merges so a base campaign never gains partial DLC objects. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
    <xsl:template match="@*|node()">
        <xsl:copy>
            <xsl:apply-templates select="@*|node()"/>
        </xsl:copy>
    </xsl:template>

    <!-- Four villages at 311 households sustain the V9 town ceiling. -->
    <xsl:template match="Town[@id='town_comp_N1' or @id='town_comp_N2' or
                              @id='town_comp_N3' or @id='town_comp_N4']/@prosperity">
        <xsl:attribute name="prosperity">1450</xsl:attribute>
    </xsl:template>

    <!-- Two villages at 360 households cover 110% of 890 / 34 daily food. -->
    <xsl:template match="Village[@bound='Settlement.castle_N1' or @bound='Settlement.castle_N2' or
                                @bound='Settlement.castle_N3' or @bound='Settlement.castle_N4' or
                                @bound='Settlement.castle_N5' or @bound='Settlement.castle_N6' or
                                @bound='Settlement.castle_N7' or @bound='Settlement.castle_N8' or
                                @bound='Settlement.castle_N9']/@hearth[. &lt; 360]">
        <xsl:attribute name="hearth">360</xsl:attribute>
    </xsl:template>
</xsl:stylesheet>
